# BambuMaster

The owner's private version of Bambu Bar (upstream v3.2.2, MIT; [ORIGIN.md](ORIGIN.md)): a tray monitor for their Bambu
Lab H2C with 4x AMS 2 Pro, over LAN. The app in use is the Windows one, `windows/` (C#, WPF) plus `shared/` and
`rainmeter/` (desktop widgets). `Sources/` (Mac) and `linux/` are upstream's and unused.

## Rules

- Personal use only: the repo stays private, with no releases and no distribution. `LICENSE` and the About page's credit
  to NINA LABS stay. "Bambu" is Bambu Lab's trademark: rename before ever making it public.
- Builds are unsigned: the owner's Certum certificate is for public open-source projects.
- Never print the printer's access code. It lives in Credential Manager (`BambuMaster/<serial>`) and Bambu Studio's
  config on the PC.
- Commands that change the printer (pause, stop, G-code, temperatures) need the owner's OK; reading status is fine.

## Naming

Only what the owner sees says BambuMaster, so upstream changes still merge:

- Internals keep upstream's names: namespaces, `BambuBar.exe`, `bambubar://`, skin folders.
- `shared/Localizable.xcstrings` and `Loc.T`/`F`/`P` keys keep "Bambu Bar"; `Loc` swaps the name on display. A literal
  outside `Loc` says BambuMaster.
- Settings are in `%APPDATA%\BambuMaster`; logs, crash reports and widgets in `%LOCALAPPDATA%\BambuMaster`.
- Upstream's updater is off (`App.UpstreamUpdates`): it would install the original app.

## Build and install (on AstralHorizon)

There is no .NET on claudecode, so push the branch and build over `ssh astralhorizon` in `C:\GitHub\BambuMaster`:

    pwsh windows\build-local.ps1              # tests, then build\installer\BambuMaster-<version>-windows-x64.exe
    <installer> /VERYSILENT /SUPPRESSMSGBOXES /NORESTART    # restarts the app if it was running

- The .NET 10 SDK is in `%USERPROFILE%\.dotnet` only; the PATH one is 9.
- FFmpeg's DLLs sit in `build\ffmpeg\win-x64` on the PC, with a copy in `mindforge:~/bambumaster-ffmpeg/out`. Rebuild with
  `windows/ffmpeg/build.sh` on MindForge (40 s) only when `windows/ffmpeg/` changes.
- SSH has no desktop. Anything that opens a window (`--snapshot`, starting the app) needs a temporary scheduled task with
  `-LogonType Interactive`, unregistered afterwards.
- `ViewportTests` fails on this PC in upstream's code too: software Direct3D runs out of memory. Real 3D works on the
  graphics card; check it with `BambuBar.exe --snapshot <dir>` (`model3d.txt`).
- Check against the real printer: `BambuBar.exe --probe <host> <serial> keychain 12` (`keychain` = the saved code).

More detail: [docs/windows.md](docs/windows.md), upstream's guide.

## GitHub Actions

Upstream's `build.yml` runs macOS and Windows jobs on every push, and private-repo minutes are limited. Put `[skip ci]` in
commit messages, squash merges included, and test on the PC.
