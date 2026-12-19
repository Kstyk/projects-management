<div align="center">

<img src="src/ProjectsManagement.Desktop/Assets/app.ico" width="72" alt="Projects Management icon" />

# Projects Management

**One window for your local dev projects, the ports they hold and the windows they open.**

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![UI](https://img.shields.io/badge/UI-WPF%20%2B%20Fluent-5C2D91)
![License](https://img.shields.io/badge/license-MIT-green)

**English** · [Polski](README.pl.md)

</div>

![Overview](docs/screenshots/overview.png)

## Why

If you work on many projects, the day starts the same way: find the folder, open a terminal there,
type the same `npm run dev` again, then discover that port 3000 is still taken by yesterday's server.
Projects Management keeps all of that one click away.

## Features

**Overview**
- The start page checks your computer every minute, like a health check: a ring shows running projects,
  warnings and problems, and the menu tile shows how many things need tidying up
- Finds servers left running on development ports (3000, 5173, 8080, ...) outside your projects,
  a project's port taken by another program, project folders that no longer exist and terminal tabs idle for hours
- Fix each finding with one click (kill the process, free the port, choose the folder, stop the terminal),
  or tidy up everything at once after a confirmation; missing folders always wait for your decision
- "Running now" lists projects that listen on a port, with a Stop button
- Warns when one program holds a large share of the RAM, with a button that frees its memory

**Projects**
- Keep a list of project folders: add one, or scan your code folder and add everything it finds
  (detects `.git`, `package.json`, `*.sln`, `pyproject.toml`, `Cargo.toml`, `go.mod` and more)
- Search by name, folder or tag; mark favorites; add notes
- Open a project in Explorer, VS Code, Command Prompt, Windows PowerShell, PowerShell 7, Git Bash or Windows Terminal
- Save commands you run often (`npm run dev`, `dotnet watch`, ...), each with its own shell and working folder;
  a command can have several lines and then runs like a script (.cmd, .ps1 or .sh, depending on the shell)
- Built-in terminal: shells and saved commands run in tabs at the bottom of the window (PowerShell, cmd, Git Bash),
  with colours, links and copy/paste; Stop ends the command and everything it started. Or open them in a window of their own
- Every project gets a short code and colour (`SHP`, `API`), used everywhere it appears
- Optional development server port per project, so the Overview knows when something else took it
- Optional memory and CPU limit per project for its terminal tabs, so a build or dev server cannot take the whole computer
- See at a glance which projects are running and on which ports
- Logos of the main technologies of each project (React, Django, .NET, ...), read from its files
- Select several projects (Ctrl/Shift+click) to remove them from the list in one go

**Ports**
- Every TCP/UDP socket with the process that owns it, like `netstat -ano` but readable
- Each port shows the project it belongs to (the process, or its parent, runs from the project folder);
  your projects' ports are listed first
- Filter by port, PID, process or project; optional auto-refresh
- Kill the process to free a port, or open `http://localhost:<port>` in the browser

**Windows**
- All open application windows with their process and project
- Bring to front, minimize, close politely (the app can still ask to save) or kill
- Name windows to tell them apart (e.g. several Chrome windows): name one window, or add a rule
  (program + text in the title) that names matching windows again after the program restarts
- Virtual desktops (Win+Tab): see which desktop each window is on, filter by desktop, move a window to another desktop or jump to its desktop

**Resources**
- Programs with the RAM and CPU they use, all processes of a program together (Chrome is one line)
- Decide who gets the RAM and CPU first: priority, efficiency mode, memory priority (who loses RAM first
  when it runs short), graphics card; free a program's memory with one click
- Rules apply these settings to a program every time it starts (Windows forgets them when it closes)

**Sessions**
- Who is logged in, at the console or over Remote Desktop: state, client computer, logon time, idle time
- Processes of each session with their user, memory and project; kill a process
- Send a message to a session, disconnect it or log the user off (other users need administrator rights)

**Other computers**
- Control another computer that runs Projects Management: its ports, processes, windows and virtual desktops,
  from the same pages (pick the computer in the switcher above the menu)
- Finds other computers on the local network by itself; or type a name or address
- Pairing with a one-time 6-digit code; paired devices can be revoked at any time
- Open the other computer's projects and run their saved commands; windows open on that computer's screen
- Can keep running in the notification area and start with Windows, so the other computer stays reachable
- Servers without anything installed: ports, processes and Remote Desktop sessions over WinRM or DCOM (WMI),
  with your domain account or a stored login
- Traffic is HTTPS; each side remembers the other's certificate / token (see [Security](#security))

**And also**
- English and Polish UI; dark or light theme, or follow Windows
- Installer and automatic updates
- Local SQLite database per computer, with JSON export/import to move your list between machines
- Runs without administrator rights; one click restarts it elevated when you need to kill a system-owned process

<table>
  <tr>
    <td><img src="docs/screenshots/projects.png" alt="Projects" /></td>
    <td><img src="docs/screenshots/ports.png" alt="Ports" /></td>
  </tr>
  <tr>
    <td align="center">Projects with their commands</td>
    <td align="center">Ports, each with its project</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/windows.png" alt="Open windows" /></td>
    <td><img src="docs/screenshots/overview-light.png" alt="Light theme" /></td>
  </tr>
  <tr>
    <td align="center">Open windows with your names</td>
    <td align="center">Light theme</td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/screenshots/projects-light.png" alt="Projects, light theme" /></td>
  </tr>
  <tr>
    <td colspan="2" align="center">Light theme</td>
  </tr>
</table>

## Installation

1. Download `ProjectsManagement-win-Setup.exe` from the [latest release](../../releases/latest).
2. Run it. The app installs for the current user, so no administrator rights are needed,
   and it bundles .NET, so nothing else has to be installed.

New versions are downloaded in the background; you get a banner with an *Update and restart* button.

## Tech stack

| Area | Technology |
|---|---|
| Runtime | [.NET 10](https://dotnet.microsoft.com/), C# 14 |
| UI | WPF with [WPF-UI](https://github.com/lepoco/wpfui) controls in an own look inspired by CCleaner: green accent, dark/light theme |
| Built-in terminal | Windows pseudo console (ConPTY) and job objects; [xterm.js](https://xtermjs.org) (MIT) in [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Technology logos | [Simple Icons](https://simpleicons.org) (CC0); logos are trademarks of their owners |
| Fonts | [Overpass](https://overpassfont.org/) and [Martian Mono](https://github.com/evilmartians/mono), both under the SIL Open Font License, shipped with the app |
| MVVM | [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/) (source-generated properties and commands) |
| Dependency injection | Microsoft.Extensions.DependencyInjection |
| Database | SQLite via [Entity Framework Core](https://learn.microsoft.com/ef/core/), with migrations |
| Windows integration | Win32 P/Invoke (`LibraryImport`): IP Helper API for ports, `EnumWindows` and friends for windows, Toolhelp + `NtQueryInformationProcess` to tie processes to projects |
| Virtual desktops | [Slions.VirtualDesktop](https://github.com/Slion/VirtualDesktop) (adapts to the undocumented Windows API of each build) |
| Remote control | ASP.NET Core minimal API on Kestrel, hosted inside the app; self-signed HTTPS certificate, DPAPI for stored secrets |
| Localization | `.resx` files + [ResxSourceGenerator](https://github.com/dotnet/roslyn-analyzers) for strongly typed `Strings` |
| Installer and updates | [Velopack](https://velopack.io), releases hosted on GitHub Releases |
| Tests | xUnit |
| CI/CD | GitHub Actions: build and test on every push; tag `v*` builds the installer and publishes a release |

## Building from source

Requirements: Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Kstyk/projects-management.git
cd projects-management
dotnet build
dotnet test
dotnet run --project src/ProjectsManagement.Desktop
```

While developing, use a separate database so your real project list stays untouched:

```powershell
$env:PROJECTS_MANAGEMENT_DATA = "$env:TEMP\pm-dev-data"
dotnet run --project src/ProjectsManagement.Desktop
```

Build the installer locally (output in `artifacts/releases`):

```powershell
./build/Publish-Release.ps1 -Version 0.2.0
```

## Security

Remote control lets another device kill processes on your computer, so it is built to be safe by default:

- **Off by default.** Turn it on in *Computers → Remote control of this computer*. It runs while the app runs
  (window open, or in the notification area with *Settings → Running in the background*).
- **Only saved actions.** A remote device can open a project or run a command that is already saved on this
  computer, picked by id. It can never send its own path or command line to run.
- **Pairing.** A device gets access only with a 6-digit code shown on this computer. The code is valid for
  2 minutes, works once, and is discarded after 5 wrong guesses.
- **Tokens.** A paired device receives a random 256-bit token. The agent stores only its SHA-256 hash;
  the client stores it encrypted for the current Windows user (DPAPI). Revoke a device at any time.
- **HTTPS with a pinned certificate.** The agent uses a self-signed certificate. The client remembers its
  fingerprint when pairing ("trust on first use") and refuses any other certificate afterwards,
  so **pair on a network you trust**.
- **Server logins.** For servers outside your domain the user name and password are stored encrypted for your
  Windows account (DPAPI). Prefer a dedicated account with only the rights you need.
- **Network.** Use it on your home or office network, or over a VPN such as Tailscale.
  The firewall button allows the port on *private* networks only. Never forward the port to the internet.
- **Discovery.** While remote control is on, the app answers "who is there?" broadcasts on UDP port 47801
  with its computer name and HTTPS port, nothing else. Broadcasts stay inside the local network.

Found a security problem? Please open a private
[security advisory](https://github.com/Kstyk/projects-management/security/advisories/new) instead of a public issue.

## Releasing

1. Make sure `AppInfo.RepositoryUrl` in `src/ProjectsManagement.Desktop/AppInfo.cs` points to this repository;
   installed copies look for updates there.
2. Push a version tag:

   ```powershell
   git tag v0.2.0
   git push origin v0.2.0
   ```

The [release workflow](.github/workflows/release.yml) tests, builds and publishes the GitHub Release,
and installed copies update themselves.

## Project structure

```
src/
  ProjectsManagement.Core      Windows integration: ports, windows, processes, shells. No UI, no database.
  ProjectsManagement.Data      SQLite database (EF Core), settings, JSON export/import.
  ProjectsManagement.Remote    The agent (HTTPS API) and the client for other computers.
  ProjectsManagement.Desktop   WPF app: views, view models, localization, updates.
tests/
  ProjectsManagement.Core.Tests
build/
  Publish-Release.ps1          Builds the installer and update packages.
docs/
  ROADMAP.md, screenshots/
```

Conventions worth knowing before you change something:

- **Core and Data return data, not sentences.** `ProcessKiller.Kill` returns a `KillResult`;
  the Desktop project turns it into text in the user's language (`Localization/Describe.cs`).
- **All Win32 declarations live in one file**: `Core/Interop/NativeMethods.cs`.
- **View models never open windows themselves**; they go through `DialogService`.
- **Schema changes are EF Core migrations**, applied automatically at startup:

  ```powershell
  dotnet ef migrations add <Name> --project src/ProjectsManagement.Data --startup-project src/ProjectsManagement.Desktop -o Migrations
  ```

## Adding a language

1. Copy `src/ProjectsManagement.Desktop/Localization/Strings.pl.resx` to `Strings.<culture>.resx` and translate the values.
2. Add the language to `Languages.All` in `Localization/Languages.cs`.
3. Add the culture to `SatelliteResourceLanguages` in `Directory.Build.props`.

`LocalizationTests` fails when a translation misses a text or uses different `{0}` placeholders.

## Roadmap

Done: projects, ports, windows, virtual desktops, sessions, other computers (agent or agentless servers)
built-in terminal, the Overview page and window names. Next up: a phone app, a quick project switcher on a global hotkey and Git status. Details in [docs/ROADMAP.md](docs/ROADMAP.md).

## Contributing

Issues and pull requests are welcome. Please run `dotnet test` before opening a PR, and when you add
a UI text, add it to both `Strings.resx` and `Strings.pl.resx`.

## License

[MIT](LICENSE)
