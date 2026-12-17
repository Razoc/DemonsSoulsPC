using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DemonsSoulsPC.App.Services
{
    // What the game set up is, written by GameSetup next to the engine (Build\Engine\dspc-game.json).
    public class GameFeatures
    {
        public string TitleId { get; set; } = "";
        public string Version { get; set; } = "";
        public string Dump { get; set; } = "";
        // Kept for files of 0.1.x (the relinker's --to-intel conversion); the 0.2 engine needs none.
        public bool IntelConversion { get; set; }
        public DateTime SetupAt { get; set; }

        public const string FileName = "dspc-game.json";
        // The versions the engine is tested with (Demon's Souls PPSA01341: 1.07 and 1.05).
        public const string TestedVersion = "01.007.000";
        public static readonly string[] TestedVersions = { "01.007.000", "01.005.000" };

        // The engine's game patches (idle wait, memory, texture streaming, render size...) only find their code in
        // 01.005 and 01.007: other versions run without them, far slower and with more stutter, so they are refused.
        public static bool IsSupportedVersion(string? version) => TestedVersions.Contains(version ?? "");

        // Null when the dump's version is supported, else the message to show.
        public static string? UnsupportedVersionMessage(string dump)
        {
            string version;
            try { version = GameSetup.ReadParam(dump).Version; } catch { version = ""; }
            if (IsSupportedVersion(version)) return null;
            return string.IsNullOrEmpty(version)
                ? Loc.T("The game version could not be read (sce_sys/param.json). Demon’s Souls PC needs version 01.005 or 01.007 of the game (01.007 recommended).")
                : Loc.T("Game version {0} is not supported. Demon’s Souls PC needs version 01.005 or 01.007 of the game (01.007 recommended): update your dump with the 01.007 patch, then choose it again.", version);
        }

        public static void EnsureSupportedVersion(string dump)
        {
            var message = UnsupportedVersionMessage(dump);
            if (message != null) throw new UnsupportedGameVersionException(message);
        }

        public static GameFeatures? Load(string engineDir)
        {
            try
            {
                var path = Path.Combine(engineDir, FileName);
                return File.Exists(path) ? Json.Deserialize<GameFeatures>(File.ReadAllText(path)) : null;
            }
            catch
            {
                return null;
            }
        }
    }

    // The game version refusal: shown in a message box even by the windowless --prepare and --play.
    public class UnsupportedGameVersionException : InvalidOperationException
    {
        public UnsupportedGameVersionException(string message) : base(message) { }
    }

    // Since 0.2 the game runs on the KytyPS5 engine tuned for Demon's Souls (chenxiao07/KytyPS5, Build\Engine), which
    // reads the user's own decrypted dump where it is: nothing is converted, copied or written into the dump.
    // The setup checks the dump, brings the saves of 0.1.x (Build\RunHybrid\_sd) over to the engine's _SaveData,
    // removes the 0.1.x game build and remembers the dump. The engine prepares its shaders by itself on the first
    // launch; the full shader precompile (about an hour) is PrecompileAsync.
    public class GameSetup
    {
        public const string GameExe = "kyty_emulator.exe";
        public const string RunScript = "run-windows.ps1";
        public const string PrecompileScript = "precompile-windows.ps1";

        private readonly string _root;
        private readonly string _engine;

        public GameSetup(string rootDirectory)
        {
            _root = rootDirectory;
            _engine = EngineDirectory(rootDirectory);
        }

        public static string EngineDirectory(string root) => Path.Combine(root, "Build", "Engine");

        // Logs are written from the setup thread and from progress handlers on the UI thread: one lock, a few
        // retries if another program holds the file, and never an exception (a lost log line must not stop a setup).
        private static readonly object LogLock = new object();

        public static void AppendLog(string path, string text)
        {
            lock (LogLock)
            {
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try { File.AppendAllText(path, text); return; }
                    catch (IOException) { System.Threading.Thread.Sleep(20); }
                    catch { return; }
                }
            }
        }

        public bool IsReleaseLayout =>
            File.Exists(Path.Combine(_engine, GameExe)) && File.Exists(Path.Combine(_engine, RunScript));

        public async Task<GameFeatures> RunAsync(string dump, IProgress<(int Percent, string Message)>? progress = null)
        {
            return await Task.Run(() => Run(dump, progress));
        }

        private GameFeatures Run(string dump, IProgress<(int Percent, string Message)>? progress)
        {
            void Report(int percent, string message) => progress?.Report((percent, message));
            if (!IsReleaseLayout)
                throw new InvalidOperationException(Loc.T("The runtime files are missing (Build\\Engine\\kyty_emulator.exe). Install Demon’s Souls PC again."));
            if (!IsGame(dump))
                throw new InvalidOperationException(Loc.T("eboot.bin not found in the game folder."));

            var (titleId, version) = ReadParam(dump);
            var features = new GameFeatures { TitleId = titleId, Version = version, Dump = dump, SetupAt = DateTime.Now };
            var logPath = Path.Combine(_root, "Logs", "setup.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            void Log(string line) => AppendLog(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {line}\r\n");
            Log($"setup from {dump}: {titleId} {version}, engine {EngineVersion(_root)}");
            if (!GameFeatures.IsSupportedVersion(version))
            {
                Log($"refused: version {version} is not supported ({string.Join(", ", GameFeatures.TestedVersions)})");
                GameFeatures.EnsureSupportedVersion(dump);
            }

            Log(MemoryCheck.RemoveMemorySavings(_engine));
            Log(EngineTitle.Apply(_engine));

            Report(20, Loc.T("Bringing your saves over..."));
            MigrateSaves(titleId, Log);

            Report(60, Loc.T("Removing the files of the previous version..."));
            RemoveOldBuild(Log);

            File.WriteAllText(Path.Combine(_engine, GameFeatures.FileName),
                Json.Serialize(features));
            InstallationManager.SaveManifest(_root,
                InstallationManager.CreateManifest(_root, dump, version, titleId, features.SetupAt));
            Report(100, Loc.T("Done."));
            return features;
        }

        // 0.1.x kept the saves in Build\RunHybrid\_sd (SAVEDATA0PlayerProfile0\USR-DATA...); the engine reads the same
        // folders from _SaveData\<title>. Copied once, never over a save the engine already has; the old folder
        // is kept as Build\saves-0.1 (a backup) before RemoveOldBuild deletes it. A player who went back to 0.1.x
        // after a first migration has newer saves there: they get their own backup, saves-0.1-<date>, instead of
        // being skipped and then deleted with RunHybrid.
        private void MigrateSaves(string titleId, Action<string> log)
        {
            var old = Path.Combine(_root, "Build", "RunHybrid", "_sd");
            if (!Directory.Exists(old)) return;
            var target = Path.Combine(_engine, "_SaveData", string.IsNullOrEmpty(titleId) ? "PPSA01341" : titleId);
            Directory.CreateDirectory(target);
            foreach (var slot in Directory.GetDirectories(old, "SAVEDATA*"))
            {
                var dest = Path.Combine(target, Path.GetFileName(slot));
                if (Directory.Exists(dest)) { log($"save {Path.GetFileName(slot)}: already in _SaveData, kept"); continue; }
                CopyDirectory(slot, dest);
                log($"save {Path.GetFileName(slot)}: copied from 0.1.x");
            }
            var backup = Path.Combine(_root, "Build", "saves-0.1");
            if (Directory.Exists(backup))
                backup += "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            CopyDirectory(old, backup);
            log($"0.1.x saves backed up in {backup}");
        }

        // The 0.1.x game build (converted game, AnyPS5 libraries, relinker): about 200 MB plus its shader caches.
        private void RemoveOldBuild(Action<string> log)
        {
            // licenses: the 0.1.x runtime's (NVIDIA, AMD, fonts); the engine's are in Build\Engine\LICENSE(S).
            // "tools" and "licenses" are common names: removed only beside the 0.1.x relinker, so a folder of the
            // player's own (an install made in a non-empty folder) is left alone.
            var was01 = File.Exists(Path.Combine(_root, "tools", "relinker.exe"));
            foreach (var dir in was01
                ? new[] { Path.Combine(_root, "Build", "RunHybrid"), Path.Combine(_root, "tools"), Path.Combine(_root, "licenses") }
                : new[] { Path.Combine(_root, "Build", "RunHybrid") })
            {
                if (!Directory.Exists(dir)) continue;
                try { DeleteTree(dir); log($"removed {dir}"); }
                catch (Exception ex) { log($"could not remove {dir}: {ex.Message}"); }
            }
        }

        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            foreach (var dir in Directory.GetDirectories(source))
                CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
        }

        public static string EngineVersion(string root)
        {
            try { return File.ReadAllText(Path.Combine(EngineDirectory(root), "engine-version.txt")).Trim(); }
            catch { return ""; }
        }

        // Done once per engine and graphics driver: _PipelineCache\dspc-precompiled.txt holds the engine version and the
        // graphics cards' drivers the full precompile last finished for (the cache is the driver's: a new driver
        // compiles again). Missing or different: the next Play prepares the shaders first (ShaderPrepWindow).
        private const string PrecompileMarker = "dspc-precompiled.txt";

        private static string PrecompileMarkerPath(string root) => Path.Combine(EngineDirectory(root), "_PipelineCache", PrecompileMarker);

        public static string PrecompileKey(string root)
        {
            var drivers = new List<string>();
            try
            {
                using var searcher = new System.Management.ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController");
                foreach (var gpu in searcher.Get())
                {
                    var name = $"{gpu["Name"]}";
                    // Virtual displays (Parsec, Meta, remote desktop...) come and go: not the card the game runs on.
                    if (Regex.IsMatch(name, "Virtual|Parsec|Remote|Basic Display|Meta |SudoMaker|Indirect", RegexOptions.IgnoreCase)) continue;
                    drivers.Add($"{name} {gpu["DriverVersion"]}".Trim());
                }
            }
            catch { }
            // An NVIDIA card is the one the engine picks (the first discrete one): a processor's graphics beside it do not count.
            if (drivers.Any(d => d.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0))
                drivers.RemoveAll(d => d.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0);
            drivers.Sort(StringComparer.Ordinal);
            // "full+translation": a marker of 0.2.0's quick run (-Quick) does not count any more (players' reports: a quarter
            // of the pipelines play met were missing, compiled in play with freezes of up to 18 s), nor one without the
            // engine's shader translation (PrecompileAsync's second step).
            return EngineVersion(root) + " | " + string.Join("; ", drivers) + " | full+translation";
        }

        public static bool PrecompileNeeded(string root)
        {
            try
            {
                if (!File.Exists(Path.Combine(EngineDirectory(root), PrecompileScript))) return false;
                var marker = PrecompileMarkerPath(root);
                return !File.Exists(marker) || File.ReadAllText(marker).Trim() != PrecompileKey(root);
            }
            catch { return false; }
        }

        // Why the shaders are prepared again: the graphics driver changed since the last full run (same engine, same
        // "full+translation" kind of run) → (old, new) as NVIDIA numbers them (621.24), else null (first time, new engine).
        public static (string Old, string New)? DriverChange(string root)
        {
            try
            {
                var marker = PrecompileMarkerPath(root);
                if (!File.Exists(marker)) return null;
                var saved = File.ReadAllText(marker).Trim().Split('|');
                var now = PrecompileKey(root).Split('|');
                if (saved.Length != 3 || now.Length != 3) return null;
                if (saved[0].Trim() != now[0].Trim() || saved[2].Trim() != now[2].Trim() || saved[1].Trim() == now[1].Trim()) return null;
                // Several cards ("AMD ... ; Intel ..."): the first one whose driver changed, not the last in the list.
                var old = saved[1].Split(';');
                var cur = now[1].Split(';');
                for (var i = 0; i < Math.Min(old.Length, cur.Length); i++)
                    if (old[i].Trim() != cur[i].Trim()) return (DriverNumber(old[i]), DriverNumber(cur[i]));
                return (DriverNumber(saved[1]), DriverNumber(now[1]));
            }
            catch { return null; }
        }

        // "NVIDIA GeForce RTX 5070 32.0.16.2124" → "621.24" (NVIDIA's number: the last 5 digits of the last two
        // parts); other cards → their Windows version.
        private static string DriverNumber(string drivers)
        {
            var match = Regex.Match(drivers, @"(\d+)\.(\d+)\.(\d+)\.(\d+)\s*$");
            if (!match.Success) return drivers.Trim();
            if (drivers.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return match.Value;
            var digits = (match.Groups[3].Value + match.Groups[4].Value.PadLeft(4, '0'));
            if (digits.Length < 5) return match.Value;
            digits = digits.Substring(digits.Length - 5);
            return digits.Substring(0, 3) + "." + digits.Substring(3);
        }

        public static void MarkPrecompiled(string root)
        {
            try
            {
                var marker = PrecompileMarkerPath(root);
                Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
                File.WriteAllText(marker, PrecompileKey(root) + Environment.NewLine);
            }
            catch { }
        }

        // The full shader precompile (the engine's precompile-windows.ps1, run hidden): every shader and pipeline of
        // the game compiled once for this graphics card, so nothing stutters the first time it appears. About an hour
        // with the CPU fully loaded; stopping it keeps what is done and the next run continues. Progress from its
        // "shards: 120 of 1096 done (10%)" lines; output in Logs\precompile.log.
        public static async Task<int> PrecompileAsync(string root, string dump, IProgress<(int Percent, string Message)>? progress,
            System.Threading.CancellationToken cancel = default)
        {
            var logs = Path.Combine(root, "Logs");
            Directory.CreateDirectory(logs);
            // One precompile per install at a time (0.2.5, a player's "code -1"): a launcher that updates itself while
            // preparing starts its new exe, which prepared again while the old run was still being stopped. The lock file
            // goes with its process, even a killed one; a new launcher waits up to 20 s for the old one to leave.
            FileStream? held = null;
            for (int attempt = 0; attempt < 40 && held == null; attempt++)
            {
                try { held = new FileStream(Path.Combine(logs, "precompile.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
                catch (IOException) { await Task.Delay(500); }
            }
            if (held == null) return AlreadyRunning;
            using (held) return await PrecompileHeldAsync(root, dump, logs, progress, cancel);
        }

        // PrecompileAsync's code when another launcher is preparing the same install.
        public const int AlreadyRunning = 91;

        // The precompile script this launcher runs, stopped when the launcher ends however it ends (App.OnExit).
        private static Process? _running;

        public static void StopRunningPrecompile()
        {
            var process = _running;
            try { if (process != null && !process.HasExited) KillTree(process); } catch { }
        }

        // A precompile left running by a launcher that ended without stopping it (0.2.5: a self-update's restart). It
        // still held the pipeline store, and the next run's merge could not replace it ("Accès refusé", a player's report
        // of 27/11). Holding the install's lock, this launcher knows any precompile of this engine is such an orphan.
        private static int StopOrphanPrecompile(string engine)
        {
            var script = Path.Combine(engine, PrecompileScript);
            var copies = Path.Combine(engine, "_PipelineCache", "precompile-as-emulator") + Path.DirectorySeparatorChar;
            int stopped = 0;
            try
            {
                using var searcher = new System.Management.ManagementObjectSearcher(
                    "SELECT ProcessId, ExecutablePath, CommandLine FROM Win32_Process WHERE Name = 'powershell.exe' OR Name = 'kyty_emulator.exe'");
                foreach (var found in searcher.Get())
                {
                    var command = $"{found["CommandLine"]}";
                    var exe = $"{found["ExecutablePath"]}";
                    if (command.IndexOf(script, StringComparison.OrdinalIgnoreCase) < 0 && !exe.StartsWith(copies, StringComparison.OrdinalIgnoreCase))
                        continue;
                    try { using var orphan = Process.GetProcessById(Convert.ToInt32(found["ProcessId"])); KillTree(orphan); stopped++; }
                    catch { } // already gone
                }
            }
            catch { }
            return stopped;
        }

        private static async Task<int> PrecompileHeldAsync(string root, string dump, string logs, IProgress<(int Percent, string Message)>? progress,
            System.Threading.CancellationToken cancel)
        {
            var engine = EngineDirectory(root);
            // Always the full run: every shader and pipeline of the game. (0.2.0's -Quick left about a quarter of the
            // pipelines play met, compiled in play with freezes of up to 18 s in players' reports.)
            var arguments = new List<string> { "-Game", dump };
            var psi = PowerShell(Path.Combine(engine, PrecompileScript), arguments, engine);
            var orphans = StopOrphanPrecompile(engine);
            using var log = new StreamWriter(Path.Combine(logs, "precompile.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
            if (orphans > 0) log.WriteLine($"launcher: stopped {orphans} precompile process(es) left running by an earlier launcher");
            using var process = new Process { StartInfo = psi };
            var shards = new Regex(@"shards:\s*(\d+)\s+of\s+(\d+)\s+done\s*\((\d+)%\)");
            void Line(string? text)
            {
                if (text == null) return;
                lock (log) log.WriteLine(text);
                var match = shards.Match(text);
                if (match.Success)
                    progress?.Report((int.Parse(match.Groups[3].Value), string.Format(Loc.T("Precompiling shaders: {0} of {1}"), match.Groups[1].Value, match.Groups[2].Value)));
                else if (text.TrimStart().StartsWith("seeds:", StringComparison.OrdinalIgnoreCase) || text.IndexOf(" planning:", StringComparison.OrdinalIgnoreCase) >= 0)
                    progress?.Report((-1, Loc.T("Prep.Planning")));
                else if (text.IndexOf(" merging the shards", StringComparison.OrdinalIgnoreCase) >= 0)
                    progress?.Report((-1, Loc.T("Prep.Merging")));
                else if (text.IndexOf("ready to play", StringComparison.OrdinalIgnoreCase) >= 0)
                    progress?.Report((-1, Loc.T("Prep.CommonReady")));
            }
            process.OutputDataReceived += (s, e) => Line(e.Data);
            process.ErrorDataReceived += (s, e) => Line(e.Data);
            process.Start();
            _running = process;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            using (cancel.Register(() => KillTree(process)))
                await Task.Run(() => process.WaitForExit());
            _running = null;
            lock (log) log.Dispose(); // the translation step appends to the same file
            if (process.ExitCode != 0 || cancel.IsCancellationRequested) return process.ExitCode;

            // Then the engine's shader translation (what showed "Preparing shaders" before or during play): done here
            // too, so the game starts with nothing left to prepare.
            bool translated;
            try { translated = await new LauncherService(root).PrefetchShadersAsync(progress, cancel); }
            catch (Exception ex) { AppendLog(Path.Combine(logs, "precompile.log"), "translation: " + ex + "\r\n"); translated = false; }
            if (cancel.IsCancellationRequested) return process.ExitCode;
            if (!translated) return TranslationFailed;
            MarkPrecompiled(root);
            return 0;
        }

        // PrecompileAsync's code when the pipelines were compiled but the engine's shader translation did not finish.
        public const int TranslationFailed = 90;

        // Windows PowerShell running one of the engine's scripts without a window (the user never opens a script).
        public static ProcessStartInfo PowerShell(string script, IEnumerable<string> arguments, string workingDirectory)
        {
            var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var exe = Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
            if (!File.Exists(exe)) exe = "powershell.exe";
            var all = new List<string> { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script };
            all.AddRange(arguments);
            return new ProcessStartInfo
            {
                FileName = exe,
                Arguments = string.Join(" ", all.Select(Quote)),
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
        }

        // Windows command-line quoting (CommandLineToArgvW rules): backslashes are literal except before a quote, so
        // those just before an inner quote or the closing quote are doubled. Without it, a folder typed with a final
        // backslash (D:\PS5 Games\Demon's Souls\) ended in \" and swallowed every option after it.
        public static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"', ';', '&', ',' }) < 0) return a;
            var sb = new StringBuilder("\"");
            var slashes = 0;
            foreach (var c in a)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') { sb.Append('\\', slashes * 2 + 1); sb.Append('"'); }
                else { sb.Append('\\', slashes); sb.Append(c); }
                slashes = 0;
            }
            sb.Append('\\', slashes * 2);
            return sb.Append('"').ToString();
        }

        // The script and what it started (the engine, the shader tool).
        public static void KillTree(Process process)
        {
            try
            {
                using var kill = Process.Start(new ProcessStartInfo("taskkill", $"/T /F /PID {process.Id}") { CreateNoWindow = true, UseShellExecute = false });
                kill?.WaitForExit(5000);
            }
            catch { }
        }

        // Demon’s Souls (PS5 remake) in any region: the concept ID shared by its regional releases (10000368 for
        // PPSA01341), or the title name in param.json.
        public const string DemonsSoulsConceptId = "10000368";

        // A game the engine can read: the dump folder, or that folder packed into one ZArchive file (issue #25; about two
        // thirds of the size, read without extracting it).
        public static bool IsGame(string? dump) =>
            !string.IsNullOrEmpty(dump) && (IsZar(dump) || File.Exists(Path.Combine(dump, "eboot.bin")));

        public static bool IsZar(string? dump) =>
            dump != null && dump.EndsWith(".zar", StringComparison.OrdinalIgnoreCase) && File.Exists(dump);

        // sce_sys\param.json; a .zar's is copied out by the engine's precompile program, as its scripts do.
        private static string? ParamJson(string dump)
        {
            if (!IsZar(dump))
            {
                var path = Path.Combine(dump, "sce_sys", "param.json");
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            var tool = Path.Combine(EngineDirectory(AppDomain.CurrentDomain.BaseDirectory), "kyty_shader_precompile.exe");
            if (!File.Exists(tool)) return null;
            var copy = Path.GetTempFileName();
            try
            {
                using var process = Process.Start(new ProcessStartInfo(tool, $"--game {Quote(dump)} --param {Quote(copy)}") { UseShellExecute = false, CreateNoWindow = true });
                if (process == null) return null;
                if (!process.WaitForExit(30000)) { process.Kill(); return null; }
                return process.ExitCode == 0 ? File.ReadAllText(copy) : null;
            }
            finally { try { File.Delete(copy); } catch { } }
        }

        public static bool IsDemonsSouls(string dump)
        {
            try
            {
                var param = ParamJson(dump);
                if (param == null) return false;
                var root = Json.Object(Json.Parse(param));
                if (root == null) return false;
                if (root.TryGetValue("conceptId", out var concept) && concept is string or int or long &&
                    Convert.ToString(concept, System.Globalization.CultureInfo.InvariantCulture) == DemonsSoulsConceptId)
                    return true;
                if (Json.Object(root.TryGetValue("localizedParameters", out var localized) ? localized : null) is { } languages)
                    foreach (var language in languages.Values)
                        if (new string(Json.Text(Json.Object(language), "titleName").Where(char.IsLetter).ToArray()).ToUpperInvariant().Contains("DEMONSSOULS"))
                            return true;
            }
            catch { }
            return false;
        }

        public static (string TitleId, string Version) ReadParam(string dump)
        {
            var param = ParamJson(dump);
            if (param == null) return ("", "");
            var root = Json.Object(Json.Parse(param));
            return (Json.Text(root, "titleId"), Json.Text(root, "contentVersion"));
        }

        // Deletes a folder this setup made. Junctions are removed as links, never followed into the dump.
        public static void DeleteTree(string path)
        {
            if (!Directory.Exists(path)) return;
            var info = new DirectoryInfo(path);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                Directory.Delete(path, false);
                return;
            }
            foreach (var dir in info.GetDirectories()) DeleteTree(dir.FullName);
            foreach (var file in info.GetFiles())
            {
                file.Attributes = FileAttributes.Normal;
                file.Delete();
            }
            Directory.Delete(path, false);
        }
    }
}
