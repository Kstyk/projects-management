# Roadmap

## Phase 1: MVP (done)

- Project list: add a folder, scan a folder for projects, search, tags, favorites, notes
- Open a project in Explorer, VS Code, Command Prompt, Windows PowerShell, PowerShell 7, Git Bash, Windows Terminal
- Saved commands per project, each with its own shell and optional working folder
- Ports: TCP/UDP sockets with the owning process, filter, auto-refresh, kill, open in browser
- Windows: list, bring to front, minimize, close, kill
- Settings: tool detection, Git folder override, English/Polish UI, JSON export/import, restart as administrator
- Installer and automatic updates (Velopack + GitHub Releases)

## Phase 2: Virtual desktops (done)

- Windows page shows windows from every virtual desktop (before, windows on other desktops were hidden)
- Desktop column: pick another desktop to move the window there
- Filter by desktop, "go to this window's desktop", bringing a window to front switches desktop first

## Phase 3: Machine abstraction (done)

Refactor only: pages talk to an `IMachine` ("this computer" today) instead of static helpers,
so the same pages can show another computer. Each machine declares what it supports
(ports, processes, windows, desktops, projects, sessions).

## Phase 4: Agent on your own computers (done)

- The app on the other computer runs in the background (tray, starts with Windows) and exposes an API
- Off by default; HTTPS with a self-signed certificate pinned on first connection;
  pairing with a 6-digit code gives a token; paired devices can be revoked
- Machine switcher in the side menu and a "Machines" page to add, test and remove computers
- Works on the local network or over a VPN such as Tailscale; never expose the port to the internet

Done: agent, pairing, revoking, HTTPS with a pinned certificate, machine switcher, Computers page;
Ports, Windows and virtual desktops work on remote computers.

Also done: running in the notification area and starting with Windows (the agent keeps working with the
window closed), one running copy per computer, remote Projects (list, open, run saved commands).

## Phase 5: Servers without an agent, RDP sessions (done)

- Ports and processes over WinRM/CIM, for domain-joined servers (your Windows account)
  and workgroup servers (stored credentials, encrypted with Windows DPAPI)
- Sessions page: users logged in over Remote Desktop, their processes; send a message,
  disconnect, log off, kill a process. Also works for this computer.

Done: Sessions page for this computer and for computers with the agent.
Also done: servers without the agent over WinRM or DCOM (CIM) and remote Terminal Services, with the
current Windows account or a stored, DPAPI-encrypted login.

## Phase 6: "Linie" redesign (done)

- Own look inspired by transit signage: Overpass and Martian Mono fonts, Windows accent colour,
  dark/light theme setting, route-map side menu and a faint route-map backdrop
- Project line codes and colours; saved commands shown like a departures board
- Ports tied to projects: the Ports page shows each port's project, the Projects page shows which
  projects are running and on which ports
- Sort arrows in tables, removing several projects at once
- Project line on the Windows and Sessions pages too
- Other computers found on the local network (UDP broadcast) in Add computer
- Technology logos per project (Simple Icons), detected from package.json, requirements.txt, *.csproj, ...

## Phase 7: Built-in terminal (done)

- Shells and saved commands run in tabs inside the app (ConPTY + xterm.js in WebView2), PowerShell, cmd and Git Bash
- Each tab is a job object: Stop or closing the app ends the command and every process it started
- Processes started in a tab belong to its project, so their ports show the project's line
- Separate windows stay available (the ↗ buttons); remote computers still open terminals on their own screen

Next: terminals of another computer shown here (through the agent), editing remote projects.

## Phase 8: CCleaner-inspired look, Overview (done)

- New look: dark side menu with icon tiles, cards, green accent, filled action buttons; replaces the route-map menu
- Overview page (start page): ring with running projects, warnings and problems; finds servers left on
  development ports, a project's port taken by another program, missing project folders and idle terminal tabs;
  one-click fixes or "Tidy up everything"; background check every minute with a badge on the menu tile
- Optional development server port per project
- Window names: name one window, or a naming rule (program + title text) that survives program restarts

## Phase 9: Resources (done)

- Resources page: programs (processes grouped by executable) with memory and CPU, read with one
  NtQuerySystemInformation call; priority, efficiency mode, memory priority, graphics card, free memory
- Resource rules applied to programs as they start (background check every 3 s)
- Memory and CPU limits per project for its terminal tabs (job object limits)
- Overview warns when one program holds at least a quarter of the RAM

## Phase 10: Phone

- Web app (PWA) served by the agent, paired with a QR code: projects and commands, ports, windows, desktops

## Ideas for later

- A global hotkey (e.g. `Ctrl+Alt+P`) that opens a quick project switcher
- Git status per project: branch, uncommitted changes, ahead/behind
- "Stop everything started for project X" across all its terminal tabs
- Highlight port conflicts between projects
- Remember "Skip" on the Overview across restarts
- Open a project on a chosen virtual desktop
- Window and process icons in the lists
- Project templates, command output log
- Avalonia UI for Linux/macOS
