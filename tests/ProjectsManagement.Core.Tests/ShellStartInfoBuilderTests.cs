using ProjectsManagement.Core.Shells;

namespace ProjectsManagement.Core.Tests;

public class ShellStartInfoBuilderTests
{
    private const string Folder = @"C:\Code\my app";

    [Fact]
    public void Cmd_without_command_just_opens_in_folder()
    {
        var info = ShellStartInfoBuilder.Build(ShellKind.Cmd, "cmd.exe", Folder);

        Assert.Equal(Folder, info.WorkingDirectory);
        Assert.Equal("", info.Arguments);
    }

    [Fact]
    public void Cmd_keeps_quotes_inside_the_command()
    {
        var info = ShellStartInfoBuilder.Build(ShellKind.Cmd, "cmd.exe", Folder, "\"C:\\Tools\\my tool.exe\" --flag \"a b\"");

        Assert.Equal("/S /K \"\"C:\\Tools\\my tool.exe\" --flag \"a b\"\"", info.Arguments);
    }

    [Theory]
    [InlineData(ShellKind.WindowsPowerShell)]
    [InlineData(ShellKind.PowerShell)]
    public void PowerShell_runs_command_and_stays_open(ShellKind shell)
    {
        var info = ShellStartInfoBuilder.Build(shell, "pwsh.exe", Folder, "npm run dev");

        Assert.Equal(["-NoLogo", "-NoExit", "-Command", "npm run dev"], info.ArgumentList);
        Assert.Equal(Folder, info.WorkingDirectory);
    }

    [Fact]
    public void GitBash_starts_in_the_folder_instead_of_home()
    {
        var info = ShellStartInfoBuilder.Build(ShellKind.GitBash, @"C:\Program Files\Git\usr\bin\mintty.exe", Folder, "make build");

        Assert.Equal("1", info.Environment["CHERE_INVOKING"]);
        Assert.Equal(@"C:\Program Files\Git\git-bash.exe,0", info.ArgumentList[1]);
        Assert.Equal("make build; exec bash -i", info.ArgumentList[^1]);
    }

    [Fact]
    public void WindowsTerminal_escapes_semicolons_so_they_are_not_treated_as_new_tabs()
    {
        var info = ShellStartInfoBuilder.Build(ShellKind.WindowsTerminal, "wt.exe", Folder, "echo a; echo b");

        Assert.Equal($"-d \"{Folder}\" cmd /S /K \"echo a\\; echo b\"", info.Arguments);
        Assert.Equal("", info.WorkingDirectory);
    }
}
