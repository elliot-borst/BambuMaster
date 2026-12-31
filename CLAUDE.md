# BambuMaster

The owner's tray monitor and desktop widgets for their Bambu Lab H2C with 4x AMS 2 Pro, over LAN: `windows/` (C#,
WPF), `rainmeter/` (the widgets) and `shared/` (printer data, texts, fixtures).

## Rules

- Public, keeps the name BambuMaster, and ships signed GitHub releases that installed copies update to (owner,
  2026-12-31). It is unofficial: say it isn't affiliated with Bambu Lab wherever it is presented. Licence: GPL-3.0
  (`LICENSE`).
- The project stands on its own (owner, 2026-12-30): name only BambuMaster in code, texts, docs and commits. Two
  exceptions: `LICENSE-BambuBar.txt`, the MIT licence of Bambu Bar by NINA LABS that BambuMaster started from (its
  copyright notice is a condition of that licence, so it stays complete in the repo and the install folder), and the one
  credit line for it in the README.
- The app has no About page, support links or licence box.
- The owner lets agents build and install new versions right away, without asking, and wants them signed with their Certum
  certificate through SimplySign (2026-12-30). For this repo that overrides the global "public projects only" signing rule.
  "Release" means installing on their PC.
- Never print the printer's access code. It lives in Credential Manager (`BambuMaster/<serial>`) and Bambu Studio's
  config on the PC.
- Commands that change the printer (pause, stop, G-code, temperatures) need the owner's OK; reading status is fine.

Settings are in `%APPDATA%\BambuMaster`; logs, crash reports and widgets in `%LOCALAPPDATA%\BambuMaster`.

## Build and install (on AstralHorizon)

There is no .NET on claudecode, so push the branch and build over `ssh astralhorizon` in `C:\GitHub\BambuMaster`:

    pwsh windows\build-local.ps1              # tests, sign, then build\installer\BambuMaster-<version>-windows-x64.exe
                                              # the version is a whole number; the script raises it every build
    <installer> /VERYSILENT /SUPPRESSMSGBOXES /NORESTART    # from the desktop session (below): it restarts the app

- Signing needs SimplySign Desktop logged in on the PC (the owner's phone code); then it works over SSH too.
- **Releases (#44):** publish the signed installer as GitHub release `v<N>`, with exactly the name the build gave it:
  `gh release create v<N> build\installer\BambuMaster-<N>-windows-x64.exe --title "BambuMaster <N>" --notes "…"`.
  Installed copies (`%LOCALAPPDATA%\Programs\BambuMaster`) check `releases/latest` a minute after they start and every
  hour, download that setup, run it only if the owner's certificate signed it and its version info says it is release
  N (`Platform/Signing.cs`, `Core/Updating/InstallerVersion.cs`), and install once the window and tray panel are
  closed. The log is `%LOCALAPPDATA%\BambuMaster\Logs\updates.log`. Never publish an unsigned build.
- The .NET 10 SDK is in `%USERPROFILE%\.dotnet` only; the PATH one is 9.
- FFmpeg's DLLs sit in `build\ffmpeg\win-x64` on the PC, with a copy in `mindforge:~/bambumaster-ffmpeg/out`. Rebuild with
  `windows/ffmpeg/build.sh` on MindForge (40 s) only when `windows/ffmpeg/` changes.
- SSH has no desktop. Anything that opens a window (`--snapshot`, starting the app, the installer) needs a temporary scheduled task with
  `-LogonType Interactive`, unregistered afterwards.
- `ViewportTests` uses the graphics card, so it is skipped over SSH, where 3D is off (WPF draws in software). Run the
  tests from the desktop session to cover it. `BAMBUMASTER_3D=warp` turns 3D off on this PC: WARP only
  works while WPF draws in software (#4, #15). Check real 3D with `BambuMaster.exe --snapshot <dir>` (`model3d.txt`).
- The Large widget is drawn twice, from the same numbers: `widget.lua` (the desktop) and `WidgetCard.cs` (the Widgets
  page). Change both, then `rainmeter/tests/run.sh` (LuaJIT; `pip install lupa` has one).
- Check against the real printer: `BambuMaster.exe --probe <host> <serial> keychain 12` (`keychain` = the saved code).

Before changing how anything in the window looks, or adding a page, card or control, read [DESIGN.md](DESIGN.md) and the
shared guide it points to: colours, sizes, components, and the rule that every page fits one screen without scrolling.

More detail: [docs/windows.md](docs/windows.md).

## GitHub

No CI runs the tests on every change: test on the PC. Two workflows are for releases, started by hand on main:
`release-build.yml` builds and tests the install image unsigned, and `release-check.yml` installs a draft release's signed
setup and runs the updater's own check on it. See Releases in [docs/windows.md](docs/windows.md).
