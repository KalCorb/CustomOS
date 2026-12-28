# CustomOS 2001

A retro desktop and taskbar for Windows 11. Explorer stays running underneath.

## Get started

Download **CustomOS.exe** from [Releases](https://github.com/KalCorb/CustomOS/releases/latest) and run it from its own writable folder. The wallpaper is embedded. The first release targets a primary monitor with the Windows taskbar at the bottom.

- **Desk** opens a desktop with draggable shortcuts. Right-click for themes and layouts. Escape returns to Windows.
- **Start** opens apps including Calculator, My Files, Notepad, Pixel Paint and the audio player. Click Name, Type or Modified in My Files to sort. Click again to reverse.
- Click a running task to switch or minimize it. Right-click for window commands. If focus is refused, click the same button again within four seconds to minimize.
- **VOL** opens the audio mixer. The clock opens Calendar. Reminders need CustomOS to be running.
- Right-click empty taskbar space for the Windows tray or to exit. The CRT overlay and optional cursor theme affect the desktop while running.

Settings, layouts, reminders, reminder history and the sticky note stay in the current user's local CustomOS application data folder. Anyone using that Windows profile can read those files.

## Updates

A normal launch checks the latest public GitHub release. The app verifies the release manifest signature against the embedded public key, then checks the downloaded executable's SHA-256 and version. A failed check starts the local copy. A successful replacement keeps the previous executable beside it. Windows may show a warning for unsigned executables. The release manifest signature is independent of Authenticode.

## Development

Run `Build.cmd` on Windows with .NET Framework 4.8. It compiles, runs the test harness and offscreen previews, then publishes locally. Close open CustomOS panels to allow a live handoff. Source builds use the same release channel, so change the feed and public key for a fork.

For a new release, increment the assembly version in Startup.cs, run Build.cmd, then run Sign.ps1 with the matching private key on the maintainer's Windows account. Publish CustomOS.exe and release.txt together in a stable GitHub release. Never commit signing keys or personal settings.

