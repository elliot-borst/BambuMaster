using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using BambuMaster.Core;
using BambuMaster.Core.Updating;

namespace BambuMaster.Platform;

/// <summary>Where the updater is: what Settings → Updates shows in its button.</summary>
public enum UpdateState
{
    /// <summary>Nothing checked yet this run.</summary>
    Idle,
    Checking,
    UpToDate,
    Downloading,
    /// <summary>A newer release is downloaded and checked: it installs once nothing of BambuMaster is open.</summary>
    Ready,
    /// <summary>A newer release is out, but this copy doesn't update itself (not installed by the installer, or no setup
    /// for this PC): the button opens the release.</summary>
    Available,
    /// <summary>GitHub couldn't be reached or the download broke off: tried again at the next check.</summary>
    Failed,
    /// <summary>The release's setup failed the signature or version check: never run, not downloaded again this run.</summary>
    Blocked,
}

/// <summary>
/// BambuMaster updates itself from its public GitHub releases (#44). It checks a minute after it starts and every hour,
/// or when Settings asks. A copy the installer put in <c>%LOCALAPPDATA%\Programs\BambuMaster</c> downloads a newer
/// release's setup, keeps the file open so nothing can swap it, checks that the owner signed it and that it is that
/// release (<see cref="Signing"/>, <see cref="InstallerVersion"/>), and runs it silently once the window and the tray
/// panel are closed. The setup stops BambuMaster, installs, and starts it again in the tray. The printer doesn't notice:
/// a print carries on by itself, and BambuMaster reconnects when it starts. Any other copy only shows the release.
/// </summary>
public sealed class AppUpdater : IDisposable
{
    private static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Every = TimeSpan.FromHours(1);
    private static readonly TimeSpan InstallRetry = TimeSpan.FromMinutes(1);

    private readonly Func<bool> _inUse;
    private readonly Action _quit;
    private readonly bool _installed;
    private readonly string _arch;
    private readonly DispatcherTimer _check;
    private readonly DispatcherTimer _install;
    private readonly HashSet<string> _blocked = [];
    private readonly HttpClient _api = Client(TimeSpan.FromSeconds(10));
    private readonly HttpClient _download = Client(TimeSpan.FromMinutes(10));
    private FileStream? _held;
    private bool _checking;
    private bool _disposed;

    /// <param name="inUse">True while the window or the tray panel is open: no update then.</param>
    /// <param name="quit">Lets go of everything and ends the app, once the setup is running.</param>
    public AppUpdater(Func<bool> inUse, Action quit)
    {
        _inUse = inUse;
        _quit = quit;
        _installed = ReleaseFeed.IsInstalledCopy(AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        _arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        _check = new DispatcherTimer(DispatcherPriority.Background) { Interval = FirstCheck };
        _check.Tick += (_, _) =>
        {
            _check.Interval = Every;
            _ = CheckAsync();
        };
        _install = new DispatcherTimer(DispatcherPriority.Background) { Interval = InstallRetry };
        _install.Tick += (_, _) => InstallIfIdle();
    }

    public UpdateState State { get; private set; } = UpdateState.Idle;

    /// <summary>The newer release found, when there is one.</summary>
    public int? Offered { get; private set; }

    /// <summary>Whether this copy updates itself (the installer put it there).</summary>
    public bool Installed => _installed;

    /// <summary>The release's page on GitHub, for a copy that only shows it.</summary>
    public string Page { get; private set; } = ReleaseFeed.LatestPage;

    /// <summary>The state changed (on the UI thread).</summary>
    public event Action? Changed;

    public void Start()
    {
        SweepOldDownloads();
        _check.Start();
    }

    /// <summary>Asks GitHub for the latest release; downloads and checks it when it is newer and this copy is installed.</summary>
    public async Task CheckAsync()
    {
        if (_checking || _disposed || State is UpdateState.Ready or UpdateState.Downloading) return;
        _checking = true;
        try
        {
            Set(UpdateState.Checking);
            Release? release;
            try
            {
                using var response = await _api.GetAsync(ReleaseFeed.LatestApi);
                // 404 is a repo without releases yet: nothing to update to.
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    Set(UpdateState.UpToDate);
                    return;
                }
                if (!response.IsSuccessStatusCode)
                {
                    Log($"check: GitHub answered {(int)response.StatusCode}");
                    Set(UpdateState.Failed);
                    return;
                }
                release = ReleaseFeed.Parse(await response.Content.ReadAsStringAsync(), _arch);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
            {
                Set(UpdateState.Failed);
                return;
            }
            if (_disposed) return;
            var running = WholeVersion.Parse(AppVersion.Number);
            if (release is null)
            {
                Set(UpdateState.Failed);
                return;
            }
            if (WholeVersion.Compare(release.Version, running) <= 0)
            {
                Set(UpdateState.UpToDate);
                return;
            }
            Offered = release.Version[0];
            Page = release.Page;
            if (_blocked.Contains(release.Tag))
            {
                Set(UpdateState.Blocked);
                return;
            }
            if (!_installed || release.InstallerUrl is null)
            {
                Set(UpdateState.Available);
                return;
            }
            await DownloadAsync(release, running);
        }
        finally
        {
            _checking = false;
        }
    }

    private async Task DownloadAsync(Release release, int[] running)
    {
        Set(UpdateState.Downloading);
        string? path = null;
        FileStream? held = null;
        try
        {
            var folder = Path.Combine(UpdatesFolder, Guid.NewGuid().ToString("N")[..12]);
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, ReleaseFeed.InstallerName(release.Version[0], _arch));
            using (var response = await _download.GetAsync(release.InstallerUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await response.Content.CopyToAsync(output);
            }
            // From here until the setup has started, nobody else may change the file.
            held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            held?.Dispose();
            Delete(path);
            Log($"download of {release.Tag} failed: {e.Message}");
            if (!_disposed) Set(UpdateState.Failed);
            return;
        }

        // WinVerifyTrust can wait on the network (revocation): off the UI thread.
        var setup = path;
        var (ok, reason, definite) = await Task.Run(() => (Verify(setup, release.Version, running, out var why, out var bad), why, bad));
        if (_disposed)
        {
            held.Dispose();
            Delete(path);
            return;
        }
        if (!ok)
        {
            held.Dispose();
            Delete(path);
            Log($"{release.Tag} refused: {reason}");
            if (definite)
            {
                _blocked.Add(release.Tag);
                Set(UpdateState.Blocked);
            }
            else Set(UpdateState.Failed);
            return;
        }
        if (reason.Length > 0) Log($"{release.Tag}: {reason}");
        _held = held;
        Set(UpdateState.Ready);
        InstallIfIdle();
        if (State == UpdateState.Ready) _install.Start();
    }

    /// <summary>The whole check of a downloaded setup: the owner signed it, and it is release <paramref name="tag"/>,
    /// newer than <paramref name="running"/>. May wait on the network: never on the UI thread.</summary>
    public static bool Verify(string path, int[] tag, int[] running, out string reason, out bool definite)
    {
        if (!Signing.VerifyOwnerSigned(path, out reason, out definite)) return false;
        var note = reason;
        string? product, version;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            product = info.ProductName;
            version = $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}";
        }
        catch (Exception e)
        {
            reason = $"couldn't read its version info ({e.Message})";
            definite = false;
            return false;
        }
        if (!InstallerVersion.Check(product, version, tag, running, out reason))
        {
            definite = true;
            return false;
        }
        reason = note;
        return true;
    }

    /// <summary>Runs the checked setup and quits, unless the window or panel is open: then the timer tries again.</summary>
    private void InstallIfIdle()
    {
        if (State != UpdateState.Ready || _held is null || _disposed || CrashLog.Quitting) return;
        if (_inUse()) return;
        _install.Stop();
        var path = _held.Name;
        try
        {
            // RELAUNCH brings the new version back after the silent install; BACKGROUND keeps it in the tray, where this one was.
            var start = new ProcessStartInfo(path, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1 /BACKGROUND=1")
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path)!,
            };
            Process.Start(start)?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            _held.Dispose();
            _held = null;
            Delete(path);
            Log($"couldn't start the setup: {e.Message}");
            Set(UpdateState.Failed);
            return;
        }
        Log($"installing {Path.GetFileName(path)}");
        _held.Dispose();
        _held = null;
        _quit();
    }

    private void Set(UpdateState state)
    {
        if (_disposed) return;
        State = state;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _check.Stop();
        _install.Stop();
        // A setup that was downloaded but not run goes with it.
        if (_held is { } held)
        {
            var path = held.Name;
            held.Dispose();
            _held = null;
            Delete(path);
        }
        _api.Dispose();
        _download.Dispose();
    }

    /// <summary>Where setups are downloaded, one new folder each: %LOCALAPPDATA%\BambuMaster\Updates.</summary>
    public static string UpdatesFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BambuMaster", "Updates");

    /// <summary>Setups left from earlier updates (the one that installed this version included).</summary>
    private static void SweepOldDownloads()
    {
        try
        {
            if (!Directory.Exists(UpdatesFolder)) return;
            foreach (var folder in Directory.GetDirectories(UpdatesFolder))
            {
                try { Directory.Delete(folder, recursive: true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* still in use: next start */ }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* nothing to sweep */ }
    }

    private static void Delete(string? path)
    {
        if (path is null) return;
        try
        {
            File.Delete(path);
            if (Path.GetDirectoryName(path) is { } folder && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* swept at the next start */ }
    }

    /// <summary>One line per update event in %LOCALAPPDATA%\BambuMaster\Logs\updates.log (the last 200 kept).</summary>
    private static void Log(string line)
    {
        try
        {
            Directory.CreateDirectory(CrashLog.Folder);
            var file = Path.Combine(CrashLog.Folder, "updates.log");
            var lines = File.Exists(file) ? File.ReadAllLines(file).TakeLast(199).ToList() : [];
            lines.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} · {AppVersion.Number} · {line}");
            File.WriteAllLines(file, lines);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* nowhere to write */ }
    }

    private static HttpClient Client(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"BambuMaster/{AppVersion.Number}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
