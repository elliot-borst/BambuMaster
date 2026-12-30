# BambuMaster

The owner's private version of Bambu Bar (upstream v3.2.2, MIT; [ORIGIN.md](ORIGIN.md)): a tray monitor for their Bambu
Lab H2C with 4x AMS 2 Pro, over LAN. The app in use is the Windows one, `windows/` (C#, WPF) plus `shared/` and
`rainmeter/` (desktop widgets). `Sources/` (Mac) and `linux/` are upstream's and unused.

## Rules

- Personal use only: the repo stays private, with no releases and no distribution. `LICENSE` stays, also in the
  install folder. The app itself has no About page, support links, licence box or updater (owner, 2026-12-30): don't merge
  them back in from upstream. "Bambu" is Bambu Lab's trademark: rename before ever making it public.
- The owner lets agents build and install new versions right away, without asking, and wants them signed with their Certum
  certificate through SimplySign (2026-12-30). For this repo that overrides the global "public projects only" signing rule.
  "Release" means installing on their PC.
- Never print the printer's access code. It lives in Credential Manager (`BambuMaster/<serial>`) and Bambu Studio's
  config on the PC.
- Commands that change the printer (pause, stop, G-code, temperatures) need the owner's OK; reading status is fine.

## Naming

Only what the owner sees says BambuMaster, so upstream changes still merge:

- Internals keep upstream's names: namespaces, `BambuBar.exe`, `bambubar://`, skin folders.
- `shared/Localizable.xcstrings` and `Loc.T`/`F`/`P` keys keep "Bambu Bar"; `Loc` swaps the name on display. A literal
  outside `Loc` says BambuMaster.
- Settings are in `%APPDATA%\BambuMaster`; logs, crash reports and widgets in `%LOCALAPPDATA%\BambuMaster`.
- Upstream's updater and licensing are cut from the app; `Core/Updates` and `Core/Licensing` stay, unused, so upstream
  changes still merge.

## Build and install (on AstralHorizon)

There is no .NET on claudecode, so push the branch and build over `ssh astralhorizon` in `C:\GitHub\BambuMaster`:

    pwsh windows\build-local.ps1              # tests, sign, then build\installer\BambuMaster-<version>-windows-x64.exe
    <installer> /VERYSILENT /SUPPRESSMSGBOXES /NORESTART    # from the desktop session (below): it restarts the app

- Signing needs SimplySign Desktop logged in on the PC (the owner's phone code); then it works over SSH too.
- The .NET 10 SDK is in `%USERPROFILE%\.dotnet` only; the PATH one is 9.
- FFmpeg's DLLs sit in `build\ffmpeg\win-x64` on the PC, with a copy in `mindforge:~/bambumaster-ffmpeg/out`. Rebuild with
  `windows/ffmpeg/build.sh` on MindForge (40 s) only when `windows/ffmpeg/` changes.
- SSH has no desktop. Anything that opens a window (`--snapshot`, starting the app, the installer) needs a temporary scheduled task with
  `-LogonType Interactive`, unregistered afterwards.
- `ViewportTests` uses the graphics card, so it is skipped over SSH, where 3D is off (WPF draws in software). Run the
  tests from the desktop session to cover it. Never force WARP (`BAMBUBAR_3D=warp`) on this PC: Helix then recreates its
  device forever and crashes (#4). Check real 3D with `BambuBar.exe --snapshot <dir>` (`model3d.txt`).
- The Large widget is drawn twice, from the same numbers: `widget.lua` (the desktop) and `WidgetCard.cs` (the Widgets
  page). Change both, then `rainmeter/tests/run.sh` (LuaJIT; `pip install lupa` has one).
- Check against the real printer: `BambuBar.exe --probe <host> <serial> keychain 12` (`keychain` = the saved code).

More detail: [docs/windows.md](docs/windows.md), upstream's guide.

## GitHub Actions

Upstream's `build.yml` runs macOS and Windows jobs on every push, and private-repo minutes are limited. Put `[skip ci]` in
commit messages, squash merges included, and test on the PC.
