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

![Projects](docs/screenshots/projects.png)

## Why

If you work on many projects, the day starts the same way: find the folder, open a terminal there,
type the same `npm run dev` again, then discover that port 3000 is still taken by yesterday's server.
Projects Management keeps all of that one click away.

## Features

**Projects**
- Keep a list of project folders: add one, or scan your code folder and add everything it finds
  (detects `.git`, `package.json`, `*.sln`, `pyproject.toml`, `Cargo.toml`, `go.mod` and more)
- Search by name, folder or tag; mark favorites; add notes
- Open a project in Explorer, VS Code, Command Prompt, Windows PowerShell, PowerShell 7, Git Bash or Windows Terminal
- Save commands you run often (`npm run dev`, `dotnet watch`, ...), each with its own shell and working folder

**Ports**
- Every TCP/UDP socket with the process that owns it, like `netstat -ano` but readable
- Filter by port, PID or process name; optional auto-refresh
- Kill the process to free a port, or open `http://localhost:<port>` in the browser

**Windows**
- All open application windows with their process
- Bring to front, minimize, close politely (the app can still ask to save) or kill
- Virtual desktops (Win+Tab): see which desktop each window is on, filter by desktop, move a window to another desktop or jump to its desktop

**And also**
- English and Polish UI
- Installer and automatic updates
- Local SQLite database per computer, with JSON export/import to move your list between machines
- Runs without administrator rights; one click restarts it elevated when you need to kill a system-owned process

<table>
  <tr>
    <td><img src="docs/screenshots/ports.png" alt="Ports" /></td>
    <td><img src="docs/screenshots/windows.png" alt="Open windows" /></td>
  </tr>
  <tr>
    <td align="center">Ports</td>
    <td align="center">Open windows</td>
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
| UI | WPF with the [WPF-UI](https://github.com/lepoco/wpfui) Fluent theme (Mica, dark/light following Windows) |
| MVVM | [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/) (source-generated properties and commands) |
| Dependency injection | Microsoft.Extensions.DependencyInjection |
| Database | SQLite via [Entity Framework Core](https://learn.microsoft.com/ef/core/), with migrations |
| Windows integration | Win32 P/Invoke (`LibraryImport`): IP Helper API for ports, `EnumWindows` and friends for windows |
| Virtual desktops | [Slions.VirtualDesktop](https://github.com/Slion/VirtualDesktop) (adapts to the undocumented Windows API of each build) |
| Localization | `.resx` files + [ResxSourceGenerator](https://github.com/dotnet/roslyn-analyzers) for strongly typed `Strings` |
| Installer and updates | [Velopack](https://velopack.io), releases hosted on GitHub Releases |
| Tests | xUnit |
| CI/CD | GitHub Actions: build and test on every push; tag `v*` builds the installer and publishes a release |

## Building from source

Requirements: Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Kstyk/ProjectsManagement.git
cd ProjectsManagement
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
  dotnet ef migrations add <Name> --project src/ProjectsManagement.Data -o Migrations
  ```

## Adding a language

1. Copy `src/ProjectsManagement.Desktop/Localization/Strings.pl.resx` to `Strings.<culture>.resx` and translate the values.
2. Add the language to `Languages.All` in `Localization/Languages.cs`.
3. Add the culture to `SatelliteResourceLanguages` in `Directory.Build.props`.

`LocalizationTests` fails when a translation misses a text or uses different `{0}` placeholders.

## Roadmap

Next up: managing other computers from this app (an agent on your own PCs, agentless servers over WinRM,
RDP sessions), then a phone app, tray icon and Git status. Details in [docs/ROADMAP.md](docs/ROADMAP.md).

## Contributing

Issues and pull requests are welcome. Please run `dotnet test` before opening a PR, and when you add
a UI text, add it to both `Strings.resx` and `Strings.pl.resx`.

## License

[MIT](LICENSE)
