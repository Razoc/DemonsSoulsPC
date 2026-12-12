using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DemonsSoulsPC.App.Models;

namespace DemonsSoulsPC.App.Services
{
    public class InstallationManager
    {
        private readonly string _rootDirectory;
        private readonly SettingsManager _settingsManager;
        private readonly GameValidator _gameValidator;
        private readonly BuildManager _buildManager;

        public event Action<string>? StatusChanged;
        public event Action<int>? ProgressChanged;

        public InstallationManager(string rootDirectory)
        {
            _rootDirectory = rootDirectory;
            _settingsManager = new SettingsManager(rootDirectory);
            _gameValidator = new GameValidator();
            _buildManager = new BuildManager(rootDirectory);

            _buildManager.ProgressChanged += msg => StatusChanged?.Invoke(msg);
            _buildManager.ProgressPercentChanged += pct => ProgressChanged?.Invoke(pct);
            _buildManager.ErrorOccurred += err => StatusChanged?.Invoke($"Error: {err}");
        }

        public async Task<InstallationState> GetInstallationStateAsync()
        {
            var settings = _settingsManager.Load();
            var installPath = GameSetup.EngineDirectory(_rootDirectory);
            var param = ReadInstalledParam();
            var manifest = settings.InstallationManifest;
            var state = new InstallationState
            {
                InstallPath = installPath,
                GameDumpPath = settings.GameDumpPath,
                GameVersion = settings.GameVersion ?? param.Version,
                GameTitleId = settings.GameTitleId ?? param.TitleId,
                InstalledAt = manifest?.InstalledAt,
                Manifest = manifest
            };

            // Check if installation exists and is valid
            state.IsInstalled = await VerifyInstallationAsync(state.InstallPath);
            state.IsValid = state.IsInstalled;

            if (state.IsInstalled)
            {
                state.InstallSizeBytes = GetDirectorySize(state.InstallPath);
                if (state.Manifest == null)
                {
                    var exePath = Path.Combine(installPath, GameSetup.GameExe);
                    var installedAt = File.Exists(exePath) ? File.GetLastWriteTime(exePath) : (DateTime?)null;
                    state.Manifest = CreateManifest(_rootDirectory, state.GameDumpPath, state.GameVersion, state.GameTitleId, installedAt);
                    state.InstalledAt = state.Manifest.InstalledAt;
                }
            }
            else
            {
                state.ValidationError = Loc.T("Installation not found or incomplete.");
            }

            return state;
        }

        public static InstallationManifest CreateManifest(
            string rootDirectory,
            string? gameDumpPath,
            string? gameVersion,
            string? gameTitleId,
            DateTime? installedAt = null)
        {
            var installPath = GameSetup.EngineDirectory(rootDirectory);
            return new InstallationManifest
            {
                InstalledAt = installedAt ?? DateTime.Now,
                GameVersion = gameVersion ?? "",
                GameTitleId = gameTitleId ?? "",
                AnyPs5Version = ReadAnyPs5Version(rootDirectory),
                KytyVersion = ReadKytyVersion(rootDirectory),
                InstallationPath = installPath,
                GameDumpPath = gameDumpPath ?? "",
                Files = Array.Empty<string>()
            };
        }

        public static void SaveManifest(string rootDirectory, InstallationManifest manifest)
        {
            var settingsManager = new SettingsManager(rootDirectory);
            var settings = settingsManager.Load();
            settings.InstallationManifest = manifest;
            settingsManager.Save(settings);
        }

        // 0.2: no AnyPS5 any more (the engine runs the game by itself).
        public static string ReadAnyPs5Version(string rootDirectory) => "-";

        private static string ReadAnyPs5VersionOld(string rootDirectory)
        {
            var gitHash = TryReadGitShortHead(Path.Combine(rootDirectory, "Tools", "AnyPS5"));
            if (!string.IsNullOrEmpty(gitHash))
                return gitHash!;

            var kernelPrx = Path.Combine(rootDirectory, "Build", "RunHybrid", "libs", "libkernel.prx");
            if (File.Exists(kernelPrx))
            {
                var ver = Assembly.GetExecutingAssembly().GetName().Version;
                var appVer = ver != null ? $"v{ver.Major}.{ver.Minor}.{ver.Build}" : "release";
                return $"{appVer} ({File.GetLastWriteTime(kernelPrx):yyyy-MM-dd})";
            }

            return "unknown";
        }

        // The engine release (Build\Engine\engine-version.txt, "v20261121 65433d2e").
        public static string ReadKytyVersion(string rootDirectory)
        {
            var engine = GameSetup.EngineVersion(rootDirectory);
            return string.IsNullOrEmpty(engine) ? "unknown" : "KytyPS5 (chenxiao07) " + engine;
        }

        private static string ReadKytyVersionOld(string rootDirectory)
        {
            var dllPath = Path.Combine(rootDirectory, "Build", "RunHybrid", "kyty_gpu.dll");
            if (File.Exists(dllPath))
            {
                try
                {
                    var bytes = File.ReadAllBytes(dllPath);
                    var text = Encoding.ASCII.GetString(bytes);
                    var match = Regex.Match(text, @"u59-[A-Za-z0-9._-]{8,80}");
                    if (match.Success)
                        return match.Value;

                    var info = FileVersionInfo.GetVersionInfo(dllPath);
                    if (!string.IsNullOrWhiteSpace(info.ProductVersion))
                        return info.ProductVersion.Trim();
                }
                catch { }
            }

            foreach (var candidate in new[] { @"E:\DSPC-Work\source\kyty", @"C:\kyty-src19" })
            {
                var gitHash = TryReadGitShortHead(candidate);
                if (!string.IsNullOrEmpty(gitHash))
                    return gitHash!;
            }

            return "unknown";
        }

        private static string? TryReadGitShortHead(string repoDir)
        {
            try
            {
                if (!Directory.Exists(Path.Combine(repoDir, ".git")))
                    return null;

                var psi = new ProcessStartInfo("git", "rev-parse --short HEAD")
                {
                    WorkingDirectory = repoDir,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null)
                    return null;

                var output = proc.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit(3000);
                return proc.ExitCode == 0 && !string.IsNullOrEmpty(output) ? output : null;
            }
            catch
            {
                return null;
            }
        }

        public async Task<bool> VerifyInstallationAsync(string installPath)
        {
            if (!Directory.Exists(installPath))
                return false;

            // 0.2: the engine (Build\Engine) and the game set up on it (dspc-game.json, with the dump's folder).
            var requiredFiles = new[] { GameSetup.GameExe, GameSetup.RunScript, GameFeatures.FileName };

            foreach (var file in requiredFiles)
            {
                if (!File.Exists(Path.Combine(installPath, file)))
                    return false;
            }

            return true;
        }

        public async Task<bool> InstallAsync(string gameDumpPath, IProgress<SetupStep>? progress = null)
        {
            // Validate game dump first
            var gameInfo = await _gameValidator.ValidateGameDumpAsync(gameDumpPath);
            if (!gameInfo.IsValid)
            {
                throw new InvalidOperationException(gameInfo.ValidationError ?? Loc.T("Invalid game dump"));
            }

            // Save game dump path to settings
            var settings = _settingsManager.Load();
            settings.GameDumpPath = gameDumpPath;
            settings.GameVersion = gameInfo.Version;
            settings.GameTitleId = gameInfo.TitleId;
            _settingsManager.Save(settings);

            // The setup (0.2: checks the dump and brings 0.1.x saves over; nothing is converted).
            var report = new Progress<(int Percent, string Message)>(p =>
                progress?.Report(new SetupStep { Name = p.Message, Description = p.Message, ProgressPercent = p.Percent }));
            await new GameSetup(_rootDirectory).RunAsync(gameDumpPath, report);
            var success = true;

            if (success)
            {
                settings.FirstRunComplete = true;
                _settingsManager.Save(settings);
            }

            return success;
        }

        // Release installs rerun the setup on the saved dump (it rebuilds the game files and app0 only and
        // never touches the runtime that came with the download). A development install (no tools\relinker.exe)
        // is rebuilt with Tools\hybrid\make_run_hybrid.py by hand: the generic build would replace its files.
        public async Task<bool> RepairAsync(IProgress<SetupStep>? progress = null)
        {
            var settings = _settingsManager.Load();
            if (string.IsNullOrEmpty(settings.GameDumpPath))
            {
                throw new InvalidOperationException("No game dump folder is saved. Run the setup again from a fresh download, or set it with --setup.");
            }
            var setup = new GameSetup(_rootDirectory);
            if (!setup.IsReleaseLayout)
            {
                throw new InvalidOperationException("This is a development install: rebuild it with Tools\\hybrid\\make_run_hybrid.py.");
            }
            var report = new Progress<(int Percent, string Message)>(p =>
            {
                StatusChanged?.Invoke(p.Message);
                ProgressChanged?.Invoke(p.Percent);
            });
            var features = await setup.RunAsync(settings.GameDumpPath!, report);
            // The dump may have been patched since (01.005 -> 01.007): the page showed the old version until now.
            settings.GameVersion = features.Version;
            settings.GameTitleId = features.TitleId;
            _settingsManager.Save(settings);
            return true;
        }

        public Task<bool> RebuildAsync(IProgress<SetupStep>? progress = null)
        {
            return RepairAsync(progress);
        }

        // The game always runs from Build\\RunHybrid next to the app; move the whole
        // Demon’s Souls PC folder instead, then run Repair once so app0 is linked again.
        public Task ChangeInstallLocationAsync(string newPath, IProgress<SetupStep>? progress = null)
        {
            throw new InvalidOperationException(Loc.T("To move the game, close the app, move the whole Demon’s Souls PC folder, then use Repair once."));
        }

        // Removes what the setup built from the dump (the game programs, app0 and the feature file); the runtime
        // that came with the download stays, so the setup can run again. app0's links are removed as links,
        // never followed into the dump.
        public async Task UninstallAsync(bool keepGameDump = true)
        {
            await Task.Run(() =>
            {
                var installPath = GameSetup.EngineDirectory(_rootDirectory);
                if (!Directory.Exists(installPath)) return;
                // The engine and the saves (_SaveData) stay; only the game set up is forgotten.
                var features = Path.Combine(installPath, GameFeatures.FileName);
                if (File.Exists(features)) File.Delete(features);
            });

            var settings = _settingsManager.Load();
            settings.FirstRunComplete = false;
            settings.InstallPath = null;
            settings.InstallationManifest = null;
            if (!keepGameDump)
            {
                settings.GameDumpPath = null;
                settings.GameVersion = null;
                settings.GameTitleId = null;
            }
            _settingsManager.Save(settings);
        }

        public void OpenInstallFolder()
        {
            var settings = _settingsManager.Load();
            var path = GameSetup.EngineDirectory(_rootDirectory);
            if (Directory.Exists(path))
            {
                Process.Start("explorer.exe", path);
            }
        }

        public void OpenLogFolder()
        {
            var logPath = Path.Combine(_rootDirectory, "Logs");
            if (Directory.Exists(logPath))
            {
                Process.Start("explorer.exe", logPath);
            }
        }

        // Size of the files the install itself holds; links (app0's folders point into the dump) are not followed.
        private long GetDirectorySize(string path)
        {
            long size = 0;
            try
            {
                var info = new DirectoryInfo(path);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
                foreach (var file in info.GetFiles())
                {
                    try { size += file.Length; } catch { }
                }
                foreach (var dir in info.GetDirectories())
                {
                    size += GetDirectorySize(dir.FullName);
                }
            }
            catch { }
            return size;
        }

        private (string TitleId, string Version) ReadInstalledParam()
        {
            try
            {
                var (titleId, version) = GameSetup.ReadParam(GameFeatures.Load(GameSetup.EngineDirectory(_rootDirectory))?.Dump ?? "");
                return (string.IsNullOrEmpty(titleId) ? null! : titleId, string.IsNullOrEmpty(version) ? null! : version);
            }
            catch
            {
                return (null!, null!);
            }
        }

        private void CopyDirectory(string source, string target, IProgress<SetupStep>? progress)
        {
            var files = Directory.GetFiles(source, "*.*", SearchOption.AllDirectories);
            int total = files.Length;
            int current = 0;

            foreach (var file in files)
            {
                var relative = file.Substring(source.Length + 1);
                var destFile = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destFile)!);
                File.Copy(file, destFile, true);

                current++;
                if (progress != null && total > 0)
                {
                    progress.Report(new SetupStep
                    {
                        Name = "Copying files",
                        ProgressPercent = (current * 100) / total
                    });
                }
            }
        }
    }
}