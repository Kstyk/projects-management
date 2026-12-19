using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Terminals;

/// <summary>What to run in a terminal.</summary>
/// <param name="Arguments">Already quoted for the Windows command line (see <see cref="TerminalCommandLine"/>).</param>
/// <param name="Environment">Variables to add or override; the rest is inherited from this app.</param>
public sealed record TerminalStartInfo(
    string Executable,
    string Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string>? Environment = null)
{
    /// <summary>Memory and CPU limits for the shell and everything it starts; <c>null</c> for none.</summary>
    public JobLimits? Limits { get; init; }
}

/// <summary>
/// A shell running in a Windows pseudo console (ConPTY): the program thinks it writes to a real console,
/// and we get its screen output as text with VT escape codes, ready for a terminal emulator such as xterm.js.
/// </summary>
/// <remarks>
/// The shell and everything it starts (npm, node, dotnet, ...) live in one job object, so
/// <see cref="Stop"/> ends the whole tree and nothing is left behind when the app closes.
/// </remarks>
public sealed class PseudoTerminal : IDisposable
{
    private readonly nint _pseudoConsole;
    private readonly nint _job;
    private readonly nint _process;
    private readonly FileStream _input;
    private readonly FileStream _output;
    private readonly Task _reader;
    private readonly Action<string> _onOutput;
    private readonly Action<int> _onExit;
    private long _lastOutputTicks = Environment.TickCount64;
    private int _closed;

    private PseudoTerminal(
        nint pseudoConsole, nint job, nint process, int processId, FileStream input, FileStream output,
        Action<string> onOutput, Action<int> onExit)
    {
        _onOutput = onOutput;
        _onExit = onExit;
        _pseudoConsole = pseudoConsole;
        _job = job;
        _process = process;
        ProcessId = processId;
        _input = input;
        _output = output;
        _reader = Task.Factory.StartNew(ReadOutput, TaskCreationOptions.LongRunning);
        _ = Task.Factory.StartNew(WaitForExit, TaskCreationOptions.LongRunning);
    }

    public int ProcessId { get; }

    /// <param name="onOutput">Screen output of the shell; called on a background thread.</param>
    /// <param name="onExit">The shell has ended, after its last output; called on a background thread with the exit code.</param>
    /// <exception cref="Win32Exception">The shell could not be started.</exception>
    public static PseudoTerminal Start(TerminalStartInfo startInfo, int columns, int rows, Action<string> onOutput, Action<int> onExit)
    {
        // Two pipes: we write keystrokes into one end, the pseudo console reads them; and the other way round for output.
        if (!NativeMethods.CreatePipe(out var consoleInput, out var ourInput, 0, 0)
            || !NativeMethods.CreatePipe(out var ourOutput, out var consoleOutput, 0, 0))
        {
            throw new Win32Exception();
        }

        var result = NativeMethods.CreatePseudoConsole(Size(columns, rows), consoleInput, consoleOutput, 0, out var pseudoConsole);
        if (result != 0)
        {
            throw new Win32Exception(result);
        }

        // The pseudo console has its own copies now.
        consoleInput.Dispose();
        consoleOutput.Dispose();

        nint attributeList = 0;
        nint environment = 0;
        nint job = 0;
        try
        {
            attributeList = CreateAttributeList(pseudoConsole);
            environment = CreateEnvironmentBlock(startInfo.Environment);
            job = CreateKillOnCloseJob(startInfo.Limits);

            var startupInfo = new NativeMethods.StartupInfoEx { AttributeList = attributeList };
            startupInfo.StartupInfo.Size = Marshal.SizeOf<NativeMethods.StartupInfoEx>();

            // Empty standard handles: otherwise a parent that has a console of its own (e.g. a test runner)
            // passes it down, and the shell writes there instead of into the pseudo console.
            startupInfo.StartupInfo.Flags = NativeMethods.StartfUseStdHandles;

            var commandLine = $"\"{startInfo.Executable}\" {startInfo.Arguments}".TrimEnd() + '\0';
            var flags = NativeMethods.ExtendedStartupInfoPresent | NativeMethods.CreateSuspended
                | (environment != 0 ? NativeMethods.CreateUnicodeEnvironment : 0);

            if (!NativeMethods.CreateProcess(
                    null, commandLine.ToCharArray(), 0, 0, false, flags, environment,
                    startInfo.WorkingDirectory, ref startupInfo, out var processInfo))
            {
                throw new Win32Exception();
            }

            // Into the job before it runs, so even its very first child process is covered.
            NativeMethods.AssignProcessToJobObject(job, processInfo.Process);
            NativeMethods.ResumeThread(processInfo.Thread);
            NativeMethods.CloseHandle(processInfo.Thread);

            var terminal = new PseudoTerminal(
                pseudoConsole,
                job,
                processInfo.Process,
                processInfo.ProcessId,
                new FileStream(ourInput, FileAccess.Write, 1),
                new FileStream(ourOutput, FileAccess.Read, 1),
                onOutput,
                onExit);

            job = 0; // owned by the terminal now
            return terminal;
        }
        catch
        {
            NativeMethods.ClosePseudoConsole(pseudoConsole);
            ourInput.Dispose();
            ourOutput.Dispose();
            if (job != 0)
            {
                NativeMethods.CloseHandle(job);
            }

            throw;
        }
        finally
        {
            if (attributeList != 0)
            {
                NativeMethods.DeleteProcThreadAttributeList(attributeList);
                Marshal.FreeHGlobal(attributeList);
            }

            if (environment != 0)
            {
                Marshal.FreeHGlobal(environment);
            }
        }
    }

    /// <summary>Sends keystrokes or pasted text to the shell.</summary>
    public void Write(string text)
    {
        if (Volatile.Read(ref _closed) != 0)
        {
            return;
        }

        try
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            _input.Write(bytes);
            _input.Flush();
        }
        catch (IOException)
        {
            // The shell has just ended; its exit is reported separately.
        }
    }

    public void Resize(int columns, int rows)
    {
        if (Volatile.Read(ref _closed) == 0)
        {
            NativeMethods.ResizePseudoConsole(_pseudoConsole, Size(columns, rows));
        }
    }

    /// <summary>Ends the shell and every process it started.</summary>
    public void Stop()
    {
        // After the shell has ended the job handle is closed (and could even belong to something else by now).
        if (Volatile.Read(ref _closed) == 0)
        {
            NativeMethods.TerminateJobObject(_job, 1);
        }
    }

    public void Dispose()
    {
        Stop();
        ClosePseudoConsole();
    }

    private void ReadOutput()
    {
        // A decoder keeps half of a multi-byte character until the rest arrives in the next read.
        var decoder = Encoding.UTF8.GetDecoder();
        var bytes = new byte[16 * 1024];
        var characters = new char[Encoding.UTF8.GetMaxCharCount(bytes.Length)];

        try
        {
            int read;
            while ((read = _output.Read(bytes, 0, bytes.Length)) > 0)
            {
                var count = decoder.GetChars(bytes, 0, read, characters, 0);
                Volatile.Write(ref _lastOutputTicks, Environment.TickCount64);
                if (count > 0)
                {
                    _onOutput(new string(characters, 0, count));
                }
            }
        }
        catch (IOException)
        {
            // The pipe broke because the pseudo console was closed: that is the end of the output.
        }
    }

    private void WaitForExit()
    {
        NativeMethods.WaitForSingleObject(_process, NativeMethods.Infinite);
        NativeMethods.GetExitCodeProcess(_process, out var exitCode);

        // The pseudo console draws the screen in short intervals; closing it right away would drop the last
        // lines (e.g. an error message). Wait until it has been quiet for a moment, at most two seconds.
        var deadline = Environment.TickCount64 + 2000;
        while (Environment.TickCount64 - Volatile.Read(ref _lastOutputTicks) < 250 && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(50);
        }

        // Closing the pseudo console ends the output pipe, and with it the reader.
        ClosePseudoConsole();
        _reader.Wait(TimeSpan.FromSeconds(3));

        NativeMethods.CloseHandle(_process);
        _onExit(unchecked((int)exitCode));
    }

    private void ClosePseudoConsole()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        NativeMethods.ClosePseudoConsole(_pseudoConsole);
        _input.Dispose();

        // Anything the shell left running in the background ends with the job.
        NativeMethods.CloseHandle(_job);
    }

    private static NativeMethods.Coord Size(int columns, int rows) => new()
    {
        X = (short)Math.Clamp(columns, 10, 1000),
        Y = (short)Math.Clamp(rows, 2, 1000),
    };

    private static nint CreateAttributeList(nint pseudoConsole)
    {
        nint size = 0;
        NativeMethods.InitializeProcThreadAttributeList(0, 1, 0, ref size); // asks for the size
        var list = Marshal.AllocHGlobal(size);

        if (!NativeMethods.InitializeProcThreadAttributeList(list, 1, 0, ref size)
            || !NativeMethods.UpdateProcThreadAttribute(list, 0, NativeMethods.ProcThreadAttributePseudoConsole, pseudoConsole, nint.Size, 0, 0))
        {
            var error = new Win32Exception();
            Marshal.FreeHGlobal(list);
            throw error;
        }

        return list;
    }

    private static nint CreateKillOnCloseJob(JobLimits? limits)
    {
        var job = NativeMethods.CreateJobObjectW(0, null);
        if (job == 0)
        {
            throw new Win32Exception();
        }

        var information = new NativeMethods.JobObjectExtendedLimitInformationData();
        information.BasicLimitInformation.LimitFlags = NativeMethods.JobObjectLimitKillOnJobClose;
        if (limits?.MemoryLimitMegabytes is { } megabytes)
        {
            information.BasicLimitInformation.LimitFlags |= NativeMethods.JobObjectLimitJobMemory;
            information.JobMemoryLimit = (nuint)megabytes * 1024 * 1024;
        }

        NativeMethods.SetInformationJobObject(job, NativeMethods.JobObjectExtendedLimitInformation, ref information, Marshal.SizeOf(information));

        if (limits?.CpuLimitPercent is { } percent)
        {
            // A hard cap: the tab never gets more, even when the rest of the computer is idle.
            var cpu = new NativeMethods.JobObjectCpuRateControl
            {
                ControlFlags = NativeMethods.JobObjectCpuRateControlEnable | NativeMethods.JobObjectCpuRateControlHardCap,
                CpuRate = (uint)Math.Clamp(percent, 1, 100) * 100,
            };
            NativeMethods.SetJobCpuRate(job, NativeMethods.JobObjectCpuRateControlInformation, ref cpu, Marshal.SizeOf(cpu));
        }

        return job;
    }

    /// <summary>This app's environment plus the extra variables, as the sorted, double-zero-terminated block Windows expects.</summary>
    private static nint CreateEnvironmentBlock(IReadOnlyDictionary<string, string>? extra)
    {
        if (extra is null || extra.Count == 0)
        {
            return 0;
        }

        var variables = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry entry in System.Environment.GetEnvironmentVariables())
        {
            variables[(string)entry.Key] = (string?)entry.Value ?? "";
        }

        foreach (var (name, value) in extra)
        {
            variables[name] = value;
        }

        var block = new StringBuilder();
        foreach (var (name, value) in variables)
        {
            block.Append(name).Append('=').Append(value).Append('\0');
        }

        block.Append('\0');
        return Marshal.StringToHGlobalUni(block.ToString());
    }
}
