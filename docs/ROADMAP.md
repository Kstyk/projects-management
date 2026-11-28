# Roadmap

## Phase 1: MVP (done)

- Project list: add a folder, scan a folder for projects, search, tags, favorites, notes
- Open a project in Explorer, VS Code, Command Prompt, Windows PowerShell, PowerShell 7, Git Bash, Windows Terminal
- Saved commands per project, each with its own shell and optional working folder
- Ports: TCP/UDP sockets with the owning process, filter, auto-refresh, kill, open in browser
- Windows: list, bring to front, minimize, close, kill
- Settings: tool detection, Git folder override, English/Polish UI, JSON export/import, restart as administrator
- Installer and automatic updates (Velopack + GitHub Releases)

## Phase 2: Everyday comfort

- Tray icon and a global hotkey (e.g. `Ctrl+Alt+P`) that opens a quick project switcher
- Git status per project: branch, uncommitted changes, ahead/behind
- Track processes started from the app (Windows Job Objects): "stop everything started for project X"
- Link ports to projects ("this project usually listens on 3000"), highlight conflicts
- Window and process icons in the lists

## Phase 3: Remote control from a phone

- Optional HTTP API built into the app (ASP.NET Core / Kestrel), off by default
- Pairing with a QR code; every request needs the paired device's token
- Firewall rule limited to private networks
- A small web app (PWA) served by the desktop app: projects, commands, ports, windows
- Discovery on the local network via mDNS
- Remote access outside home via a VPN such as Tailscale, not by exposing the port

Bluetooth is not planned: it is a lot of work for little gain over the local network.

## Ideas for later

- Project templates ("new React app" = folder + git init + commands)
- Command output log inside the app
- Native mobile app (.NET MAUI) if the PWA turns out to be too limited
- Avalonia UI for Linux/macOS
