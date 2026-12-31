# Building BambuMaster

The app is in `windows/`; printer data, texts and test fixtures are in `shared/`.
It needs Windows 10 1903 or later, or Windows 11, on x64 or ARM64.

## Layout

| Path | What |
| --- | --- |
| `windows/src/BambuMaster.Core` | The printer layer and app logic (`net10.0`, no Windows APIs: builds and tests on macOS and Linux) |
| `windows/src/BambuMaster.Windows` | The WPF app (`BambuMaster.exe`): tray icon, panel, window, widgets host |
| `windows/tests/BambuMaster.Core.Tests` | Unit tests, against the fixtures in `shared/ModelReports` |
| `windows/tests/BambuMaster.Integration.Tests` | Tests against the Docker simulators in `shared/scripts/integration`; they skip without them |
| `windows/ffmpeg` | `build.sh` builds the minimal FFmpeg the camera decodes with; `version.txt` pins its source, toolchain (SHA-256) and configure flags |
| `windows/installer` | `BambuMaster.iss` (Inno Setup), `notices.ps1` (THIRD-PARTY-NOTICES.txt), `smoke.ps1` (install test), `licenses/`, `art/` (the wizard's pictures and `make-art.py`, which draws them) |
| `windows/tools` | `integration-test.sh`, `BambuMaster.Cli` (Core's commands on any platform), `windows-strings.txt` (Windows texts waiting for translation) |
| `shared/` | Printer art and models, HMS texts, certificates, filament names, `Localizable.xcstrings`, fixtures, simulators |

## Build and test

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run `dotnet` from `windows/`: its
`global.json` pins the SDK and selects Microsoft.Testing.Platform for `dotnet test`.

```sh
cd windows
dotnet build BambuMaster.slnx                 # everything; the WPF app builds on macOS and Linux too
dotnet test --solution BambuMaster.slnx       # unit tests (integration tests skip)
tools/integration-test.sh                  # starts the simulators in Docker, runs the integration tests
dotnet publish src/BambuMaster.Windows -c Release -r win-x64     # or win-arm64: self-contained BambuMaster.exe
```

`--probe <host> <serial> <access-code> [seconds] [--insecure-tls] [--raw-filament] [--raw-all]` connects like the
app and prints a summary: `BambuMaster.exe --probe …` on Windows, or
`dotnet run --project tools/BambuMaster.Cli -- --probe …` anywhere (`--insecure-tls` for the mock fleet). Core's
printer store also handles `--demo [scenario] [--fleet]`, `--connect <host> <serial> <code>` and
`--emulator <BambuStudio.conf> [--add-all]` (none of them saves anything).

`--probe-camera <host> <serial> <access-code> [seconds] [--jpeg|--rtsp] [--model <name>] [--out <file.png>]`
opens the camera like the app, logs the handshake and the frames, decodes them with FFmpeg and saves the first picture
as a PNG (`bambumaster-camera.png` in the temporary folder). Against the mock camera of `tools/integration-test.sh --keep`:
`dotnet run --project tools/BambuMaster.Cli -- --probe-camera 127.0.0.1 01P00C000000001 12345678 5 --rtsp`.

## Camera decoding (FFmpeg)

The camera is decoded with FFmpeg 9 (LGPL, dynamically linked, unmodified): libavcodec 63, libavutil 61
and libswscale 10, bound by hand in `Core/Camera/Decoding`. The app loads them from `ffmpeg\` beside `BambuMaster.exe`.
That's a minimal build: only the h264, hevc and mjpeg decoders and swscale, no formats, network, filters, devices,
programs, encoders, hardware acceleration or external libraries, so it is plain LGPL 2.1 or later and its source is
FFmpeg's tarball alone. About 3.5 MB on x64 and 2.4 MB on ARM64. `windows/ffmpeg/build.sh` cross-compiles it with
llvm-mingw from the source, toolchain and nasm pinned (with their SHA-256) in `windows/ffmpeg/version.txt`, which
also holds the configure flags. It checks that the DLLs export every function `FFmpeg.cs` binds and import only
Windows' own DLLs, and writes them with `LICENSE.txt` and `SOURCE.txt` (the source offer) to `<out>/<rid>/`:

```sh
windows/ffmpeg/build.sh ~/tmp/ffmpeg-work ~/tmp/ffmpeg win-x64 win-arm64   # macOS or Linux x86_64, about 2 minutes
```

The work folder keeps the downloads and the toolchain; keep it outside the repository. The DLLs come out byte for
byte the same from any folder on the same kind of host. The app loads `swresample-7.dll` too if it's there, but the minimal build doesn't have or need it.

Elsewhere the app uses Homebrew's FFmpeg on a Mac (`brew install ffmpeg`) or the system's on Linux;
`BAMBUMASTER_FFMPEG=<folder>` points anywhere else (on Windows, at `<out>/win-x64`) and `BAMBUMASTER_FFMPEG_LOG=1` lets
FFmpeg's warnings through. Without FFmpeg 9 the decoder tests skip and the camera says it needs FFmpeg.

The app only runs on Windows.

## Installer

`windows/installer/BambuMaster.iss` (Inno Setup 6.3+) builds one installer per architecture,
`BambuMaster-<version>-windows-x64.exe` and `…-arm64.exe`, from the install image in `build/windows/<rid>/` (`windows/build-local.ps1` does it all):

| In the image | From |
| --- | --- |
| `BambuMaster.exe`, the .NET runtime, `Assets\`, `AppIcon.png`, `LICENSE.txt`, `LICENSE-BambuBar.txt`, `Skins\BambuMaster\`, `Skins\version.txt` | `dotnet publish` (the csproj adds the skins from `rainmeter/Skins/BambuMaster`, their version file = app version + a hash of the skin files, and the license) |
| `ffmpeg\` | `windows/ffmpeg/build.sh` (above) |
| `Rainmeter\` | `rainmeter/ci/payload.ps1`: the installer pinned in `rainmeter/version.txt`, SHA-256 checked, installed portably, trimmed to `Rainmeter.exe`, `Rainmeter.dll` and `Languages\1033.rmlang` (the skins use only built-in measures). x64 only: the ARM64 installer carries it too (emulated) |
| `THIRD-PARTY-NOTICES.txt` | `windows/installer/notices.ps1`: Rainmeter (GPL-2.0 + where its source is), FFmpeg (`LICENSE.txt` + `SOURCE.txt`), Nunito (OFL), Fluent icons (MIT), and every package and runtime pack in `BambuMaster.deps.json`, with the license files from the restored packages (`windows/installer/licenses/` for the ones that ship none) |

```powershell
pwsh rainmeter/ci/payload.ps1 -Out build/windows/win-x64/Rainmeter -SourceDir build/release   # + rainmeter-<ver>-source.zip
pwsh windows/installer/notices.ps1 -App build/windows/win-x64
ISCC /DAppVersion=<number> /DArch=x64 /DSourceDir=$PWD\build\windows\win-x64 /DOutputDir=$PWD\build\installer windows\installer\BambuMaster.iss
```

The wizard's pictures are committed BMPs, one per Windows scale: the welcome and finish pages show the printer at work on
a green glow with the name, the other pages the app icon. To redraw them (Pillow needed):
`dotnet run --project windows/tools/BambuMaster.Cli -- --art /tmp/printer.png 588 696`, then
`python3 windows/installer/art/make-art.py /tmp/printer.png`.

What it does:

- **Per user, no admin**: `%LOCALAPPDATA%\Programs\BambuMaster`, Windows 10 1903+; the x64 installer runs only on x64
  Windows, the ARM64 one only on ARM64. A Start menu shortcut carrying the AppUserModelID `elliot-borst.BambuMaster`
  (toasts), `bambumaster://` and the AppUserModelID's name and icon under `HKCU\Software\Classes` (the app writes them
  too). An update replaces `Assets\`, `ffmpeg\`, `Rainmeter\` and `Skins\` wholesale.
- **Before copying**, it stops a `BambuMaster.exe` and a `Rainmeter.exe` running from that folder (and no other: a
  Rainmeter the person runs themselves is left alone).
- **Silent update**: `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`. If the app was running it is started again
  afterwards, with `--background` when it had been started with it (at sign-in). Interactive installs offer
  "Launch BambuMaster" on the last page.
- **Uninstall** stops both, removes the shortcut, the folder, `bambumaster://`, the AppUserModelID key, the sign-in
  entry (`Run` and Task Manager's `StartupApproved\Run` value) and the `.rmskin` association our Rainmeter registers
  for itself when the person has no Rainmeter. Settings, history and widgets (`%APPDATA%\BambuMaster`,
  `%LOCALAPPDATA%\BambuMaster`) stay unless the person says yes to removing them, or `/PURGE=1` on a silent uninstall;
  Credential Manager entries always stay.
- **Signing**: `build-local.ps1` signs the app, the installer and its uninstaller.

## Releases

A release can be built away from the machine that signs it:

1. Run `release-build.yml` on main. It builds and tests on a clean Windows machine and leaves the install image, unsigned,
   as the artifact `unsigned` for 14 days. Its version is one above the newest release.
2. Sign `BambuMaster.exe`, `BambuMaster.dll` and `BambuMaster.Core.dll` in it, and pack it with
   `windows/installer/BambuMaster.iss` from the same commit, with Inno signing the installer and its uninstaller.
3. Make a draft release `v<number>` with the installer, and run `release-check.yml` with that tag.
4. Publish the draft only after the check passes.

`BambuMaster.exe --a11y-check <dir>` (`A11yCheck.cs`) opens the panel, its menus, the stop confirmation
and every page of the window over the demo fleet, and fails on a control without a name, a glyph or meaningless
name, two same-named controls in one named group, an unnamed picture, a control Tab never reaches (or a Tab stop
without a name or focus rectangle), Enter, Space or Esc not opening or closing what they should, and "Show more" on
the Activity page losing the keyboard focus. It reads WPF's automation peers and, per window, the UI Automation
client's tree. It writes `a11y-report.txt` (with each scene's tree, names, roles, states
and Tab order; `a11y-problems.txt`).

## Version

One whole number, one higher with every `windows/build-local.ps1` build: the script takes the higher of the last build
(`build\number.txt` on the PC) and the installed app, adds 1, and keeps the last three installers. Nothing to edit by hand.
`release-build.yml` takes the newest release's number plus 1. Other builds, such as the tests, are version 0.
