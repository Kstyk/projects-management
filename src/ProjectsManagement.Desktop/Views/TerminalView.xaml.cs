using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using ProjectsManagement.Core.Shells;
using ProjectsManagement.Desktop.Services;
using ProjectsManagement.Desktop.ViewModels;

namespace ProjectsManagement.Desktop.Views;

/// <summary>
/// Shows one <see cref="TerminalSession"/> with xterm.js (Assets/Terminal/index.html) and passes
/// keystrokes, size changes and clipboard requests between the page and the shell.
/// </summary>
public partial class TerminalView
{
    private const string HostName = "terminal.projects-management.local";

    /// <summary>One browser profile for all terminals, outside the install folder (which updates replace).</summary>
    private static Task<CoreWebView2Environment>? _environment;

    private TerminalSession? _session;
    private bool _isPageReady;

    public TerminalView()
    {
        InitializeComponent();
        Browser.DefaultBackgroundColor = System.Drawing.Color.Transparent;

        Loaded += async (_, _) =>
        {
            AppThemeService.PaletteChanged += SendTheme;
            await InitializeAsync();
        };
        Unloaded += (_, _) =>
        {
            AppThemeService.PaletteChanged -= SendTheme;
            Attach(null);
        };
        DataContextChanged += (_, _) => Attach(DataContext as TerminalSession);
    }

    private static Task<CoreWebView2Environment> SharedEnvironment() =>
        _environment ??= CoreWebView2Environment.CreateAsync(
            userDataFolder: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectsManagement", "WebView2"));

    private async Task InitializeAsync()
    {
        Attach(DataContext as TerminalSession);
        if (Browser.CoreWebView2 is not null)
        {
            return;
        }

        try
        {
            await Browser.EnsureCoreWebView2Async(await SharedEnvironment());
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or COMException or InvalidOperationException)
        {
            // Without the WebView2 runtime (part of Windows 11, installed with Edge on Windows 10) there is no terminal view;
            // the shell still runs and its output is kept.
            return;
        }

        var core = Browser.CoreWebView2!;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        // Browser shortcuts (Ctrl+F, Ctrl+P, F5, ...) belong to the shell here.
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.SetVirtualHostNameToFolderMapping(HostName, Path.Combine(AppContext.BaseDirectory, "Assets", "Terminal"), CoreWebView2HostResourceAccessKind.Allow);
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.WebMessageReceived += OnMessage;

        Browser.Source = new Uri($"https://{HostName}/index.html");
    }

    private void Attach(TerminalSession? session)
    {
        if (_session == session)
        {
            return;
        }

        if (_session is not null)
        {
            _session.OutputAdded -= SendOutput;
            _session.Cleared -= SendClear;
            _session.PropertyChanged -= OnSessionChanged;
        }

        _session = session;
        if (session is null)
        {
            return;
        }

        session.OutputAdded += SendOutput;
        session.Cleared += SendClear;
        session.PropertyChanged += OnSessionChanged;

        if (_isPageReady)
        {
            SendClear();
            SendOutput(session.History);
        }
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var document = JsonDocument.Parse(e.WebMessageAsJson);
        var message = document.RootElement;

        switch (message.GetProperty("type").GetString())
        {
            case "ready":
                _isPageReady = true;
                SendTheme();
                if (_session is { } session)
                {
                    session.Resize(message.GetProperty("cols").GetInt32(), message.GetProperty("rows").GetInt32());
                    SendOutput(session.History);
                    if (session.IsSelected)
                    {
                        Post(new { type = "focus" });
                    }
                }

                break;

            case "input":
                _session?.Write(message.GetProperty("data").GetString() ?? "");
                break;

            case "resize":
                _session?.Resize(message.GetProperty("cols").GetInt32(), message.GetProperty("rows").GetInt32());
                break;

            case "copy":
                TryClipboard(() => Clipboard.SetText(message.GetProperty("text").GetString() ?? ""));
                break;

            case "paste-request":
                TryClipboard(() =>
                {
                    if (Clipboard.ContainsText())
                    {
                        Post(new { type = "paste", data = Clipboard.GetText() });
                    }
                });
                break;

            case "open-url":
                // Only web links; anything else printed in the terminal is not worth starting.
                if (Uri.TryCreate(message.GetProperty("url").GetString(), UriKind.Absolute, out var url)
                    && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
                {
                    ShellLauncher.OpenUrl(url.AbsoluteUri);
                }

                break;
        }
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TerminalSession.IsSelected) && _session?.IsSelected == true)
        {
            Post(new { type = "focus" });
        }
    }

    private void SendOutput(string text)
    {
        if (text.Length > 0)
        {
            Post(new { type = "output", data = text });
        }
    }

    private void SendClear() => Post(new { type = "clear" });

    /// <summary>Terminal colours follow the app's palette: background, text and the Windows accent for the cursor.</summary>
    private void SendTheme()
    {
        string Hex(string key, string fallback) =>
            Application.Current.TryFindResource(key) is SolidColorBrush brush
                ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}"
                : fallback;

        var accent = Hex("AccentFillColorDefaultBrush", "#F0A35E");
        var theme = AppThemeService.IsLight ? TerminalPalette.Light : TerminalPalette.Dark;

        Post(new
        {
            type = "theme",
            theme = theme with
            {
                background = Hex("Linie.Panel", theme.background),
                foreground = Hex("Linie.Text", theme.foreground),
                cursor = accent,
                cursorAccent = Hex("Linie.Panel", theme.background),
                selectionBackground = accent + "55",
            },
        });
    }

    private void Post(object message)
    {
        if (_isPageReady && Browser.CoreWebView2 is { } core)
        {
            core.PostWebMessageAsJson(JsonSerializer.Serialize(message));
        }
    }

    private static void TryClipboard(Action action)
    {
        try
        {
            action();
        }
        catch (COMException)
        {
            // Another program holds the clipboard right now; the user can simply try again.
        }
    }
}

/// <summary>The 16 terminal colours, tuned to stay readable on the app's dark and light backgrounds.</summary>
#pragma warning disable IDE1006 // names match the xterm.js theme properties
internal sealed record TerminalPalette(
    string background, string foreground, string cursor, string cursorAccent, string selectionBackground,
    string black, string red, string green, string yellow, string blue, string magenta, string cyan, string white,
    string brightBlack, string brightRed, string brightGreen, string brightYellow, string brightBlue,
    string brightMagenta, string brightCyan, string brightWhite)
#pragma warning restore IDE1006
{
    public static readonly TerminalPalette Dark = new(
        "#1F2328", "#E6E8EA", "#F0A35E", "#1F2328", "#F0A35E55",
        "#3B4048", "#F47067", "#57AB5A", "#C69026", "#539BF5", "#B083F0", "#39C5CF", "#ADBAC7",
        "#636E7B", "#FF938A", "#6BC46D", "#DAAA3F", "#6CB6FF", "#DCBDFB", "#56D4DD", "#F0F6FC");

    public static readonly TerminalPalette Light = new(
        "#FFFFFF", "#1F2328", "#B35900", "#FFFFFF", "#B3590033",
        "#24292F", "#CF222E", "#116329", "#7D4E00", "#0550AE", "#8250DF", "#1B7C83", "#6E7781",
        "#57606A", "#A40E26", "#1A7F37", "#953800", "#0969DA", "#A475F9", "#3192AA", "#8C959F");
}
