using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DemonsSoulsPC.App.Services
{
    // The engine's "memory savings of PCs short of RAM" removed. KytyPS5 (chenxiao07, src/local/local-platform.cpp,
    // LocalPlatform::EmulatorMemory) takes at start the PC's RAM less what other programs hold, and with 16 GiB or less
    // saves memory at the cost of smoothness: pipelines of the worlds left swept and made again (4.8 ms each on an RTX
    // 2080 Ti, issue #129), the engine's frees given back, smaller read-back rings, translated plans not kept. Windows
    // counts as available only what no working set holds: a 32 GB gaming PC with a browser, Discord and launchers open
    // has 15-16 GB of it (this PC: 15.6 GB), so most 32 GB PCs ran in that mode (a player's report: 15.5 GB left,
    // 12-18 FPS). No setting turns it off (KYTY_SIMULATE_RAM_MB only lowers the total), so the launcher patches the
    // engine's one computation of that value (the release v20261121, commit 65433d2e; 28 bytes at file offset 0xf2906c,
    // VA 0x140f29c6c): "usable = min(total, available + own), or total when one is unknown" becomes
    // "usable = max(total, 16 GiB + 1 MiB)", so the savings are never on, whatever the PC holds. The file's time is kept:
    // the shader translation cache's key holds the executable's size and time, and both stay. Another engine build (other
    // bytes there) is left alone. The engine's log then reads "PC memory: <total or 16385> MiB ... savings ... off".
    public static class MemoryCheck
    {
        private const long PatchOffset = 0xf2906c;

        // mov rdi,[rdi+8] ; add rdi,rbx ; cmp rdi,rsi ; cmovae rdi,rsi ; test rbx,rbx ; cmove rdi,rsi ; test rsi,rsi ; cmove rdi,rsi
        private static readonly byte[] Original = Hex("488b7f084801df4839f7480f43fe4885db480f44fe4885f6480f44fe");

        // mov rdi,rsi ; mov rax,0x400100000 ; cmp rdi,rax ; cmovb rdi,rax ; nop (8 bytes)
        private static readonly byte[] Patched = Hex("4889f748b800001000040000004839c7480f42f80f1f840000000000");

        private static byte[] Hex(string text) =>
            Enumerable.Range(0, text.Length / 2).Select(i => Convert.ToByte(text.Substring(i * 2, 2), 16)).ToArray();

        // A PC with less RAM than this keeps the engine's memory savings (0.2.8): forced off, a 16 GB PC was told it had
        // 16 GiB + 1 MiB ("16385 MiB of the PC's 15608", issue #24), held the engine's full caches and paged or closed.
        public const ulong SavingsKeptBelow = 20UL << 30;

        // Makes Build\Engine\kyty_emulator.exe hold the patch on a PC with 20 GB of RAM or more, the original bytes below
        // (an engine patched by an earlier launcher is put back). Returns a line for the logs; never throws (an engine in
        // use or another build: left as it is).
        public static string RemoveMemorySavings(string engineDir)
        {
            var exe = Path.Combine(engineDir, GameSetup.GameExe);
            try
            {
                if (!File.Exists(exe)) return "économie de mémoire : moteur absent";
                var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
                bool keep = GlobalMemoryStatusEx(ref status) && status.TotalPhys < SavingsKeptBelow;
                var time = File.GetLastWriteTimeUtc(exe);
                var current = new byte[Original.Length];
                using (var file = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (file.Length < PatchOffset + Original.Length) return "économie de mémoire : autre moteur, laissé tel quel";
                    file.Position = PatchOffset;
                    if (file.Read(current, 0, current.Length) != current.Length) return "économie de mémoire : lecture impossible";
                }
                var wanted = keep ? Original : Patched;
                if (current.SequenceEqual(wanted)) return keep ? "économie de mémoire : gardée (moins de 20 Go de RAM)" : "économie de mémoire : supprimée (moteur déjà modifié)";
                if (!current.SequenceEqual(Original) && !current.SequenceEqual(Patched)) return "économie de mémoire : autre moteur, laissé tel quel";
                using (var file = new FileStream(exe, FileMode.Open, FileAccess.Write, FileShare.Read))
                {
                    file.Position = PatchOffset;
                    file.Write(wanted, 0, wanted.Length);
                }
                File.SetLastWriteTimeUtc(exe, time);
                return keep ? "économie de mémoire : remise (moins de 20 Go de RAM)" : "économie de mémoire : supprimée (moteur modifié)";
            }
            catch (Exception ex)
            {
                return "économie de mémoire : moteur non modifié (" + ex.Message + ")";
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatusEx
        {
            public uint Length, MemoryLoad;
            public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

        private static string Gb(ulong bytes) => (bytes / (double)(1UL << 30)).ToString("0.0");

        // RAM under 20 GB (0.2.8): the game is told 11 GiB instead of 12 (KYTY_DIRECT_MEMORY_MB, the engine's own
        // switch): its texture streamer keeps less, about 1.2 GB less in Boletaria by the engine's measures.
        public static bool LowRam()
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            return GlobalMemoryStatusEx(ref status) && status.TotalPhys < SavingsKeptBelow;
        }

        // Before a start (0.2.8, issues #23/#24 "could not reserve 13824 MB for guest direct memory"): the engine commits
        // 13.5 GiB at once and about 20 GB in play. With less memory left to commit and a page file Windows does not grow,
        // the player is told and may open the setting instead of starting. True: start.
        public static bool ConfirmVirtualMemory()
        {
            const ulong Needed = 20UL << 30;
            try
            {
                var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
                if (!GlobalMemoryStatusEx(ref status) || status.AvailPageFile >= Needed) return true;
                using (var searcher = new System.Management.ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem"))
                    foreach (var pc in searcher.Get())
                        if (pc["AutomaticManagedPagefile"] is bool automatic && automatic) return true; // Windows grows it
                var answer = System.Windows.MessageBox.Show(Loc.T("Mem.LowCommit", Gb(status.AvailPageFile)), "Demon’s Souls PC",
                    System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning, System.Windows.MessageBoxResult.Yes);
                if (answer != System.Windows.MessageBoxResult.Yes) return true;
                Process.Start(new ProcessStartInfo("SystemPropertiesPerformance.exe") { UseShellExecute = true });
                return false;
            }
            catch { return true; }
        }

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr process);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int id);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        // Kept beside the patch (the user's choice): more free RAM for the game. The other programs' working sets emptied
        // right before the engine starts (what RAMMap's "Empty working sets" does: their pages go to the standby list,
        // which is available, and come back on use): this PC 15.6 -> 18.6 GB at once, 21.9 GB 20 s later. Only when less
        // than 17.5 GiB is free on a PC with more than 16.5 GiB; waits up to 10 s. Returns a line for the logs.
        public static string FreeUpForEngine()
        {
            const ulong GiB = 1UL << 30, Line = 16UL * GiB + GiB / 2;
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            if (!GlobalMemoryStatusEx(ref status)) return "RAM disponible : inconnue";
            ulong total = status.TotalPhys, before = status.AvailPhys;
            if (total <= Line || before >= Line + GiB) return $"RAM disponible : {Gb(before)} Go sur {Gb(total)} Go";
            int trimmed = 0;
            var own = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == own || p.Id == 0 || p.Id == 4) continue;
                    var handle = OpenProcess(0x0100 | 0x0400, false, p.Id); // PROCESS_SET_QUOTA | PROCESS_QUERY_INFORMATION
                    if (handle == IntPtr.Zero) continue;
                    if (EmptyWorkingSet(handle)) trimmed++;
                    CloseHandle(handle);
                }
                catch { }
                finally { p.Dispose(); }
            }
            var after = before;
            for (int i = 0; i < 40; i++)
            {
                System.Threading.Thread.Sleep(250);
                if (GlobalMemoryStatusEx(ref status)) after = status.AvailPhys;
                if (after >= Line + GiB) break;
            }
            return $"RAM disponible : {Gb(before)} Go sur {Gb(total)} Go, {Gb(after)} Go après avoir vidé la mémoire de travail de {trimmed} programmes";
        }

        // The programs holding the most RAM (working set, summed by name), this launcher left out.
        private static List<(string Name, ulong Bytes)> TopPrograms(int count)
        {
            var own = Process.GetCurrentProcess().Id;
            var sums = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == own || p.Id == 0 || p.Id == 4) continue;
                    sums[p.ProcessName] = (sums.TryGetValue(p.ProcessName, out var sum) ? sum : 0) + (ulong)p.WorkingSet64;
                }
                catch { }
                finally { p.Dispose(); }
            }
            return sums.OrderByDescending(kv => kv.Value).Take(count).Select(kv => (kv.Key, kv.Value)).ToList();
        }

        // The engine commits its guest direct memory at once at start (13 824 MiB in v20261121, memoryAddressSpace.inc):
        // when the commit left (RAM + paging file, less what is committed) is short of it, it stops with code 321,
        // "could not reserve ... direct memory" (issues #23, #24). One line for the logs: the commit left and the limit.
        public static string DescribeCommit()
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            if (!GlobalMemoryStatusEx(ref status)) return "Mémoire engageable : inconnue";
            var line = $"Mémoire engageable libre (RAM + fichier d'échange) : {Gb(status.AvailPageFile)} Go sur {Gb(status.TotalPageFile)} Go";
            if (status.AvailPageFile < EngineCommit) line += $" ; le moteur en réserve {Gb(EngineCommit)} Go au démarrage : agrandir le fichier d'échange";
            return line;
        }

        private const ulong EngineCommit = 13824UL << 20;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFree(IntPtr address, UIntPtr size, uint type);

        // The engine asks for its 13.5 GiB in one CreateFileMapping (SEC_COMMIT, memoryAddressSpace.inc). A paging file
        // Windows manages starts small after each restart (9.5 GB on a 32 GB PC, 13.2 GB of commit left with a few
        // programs open) and grows only as programs ask, a little at a time: one 13.5 GiB request finds no room and the
        // engine stops at once with code 321 (issue #23: 32 GB of RAM, closed after 3 s). Asked for in 256 MiB steps,
        // the same memory makes Windows grow the file; given back, it leaves the room to the engine (the file keeps its
        // size while the memory is held). Windows shrinks the file again within a minute of the memory being given back,
        // before the engine asks (seen: 13.9 GB, then 10.9 GB a minute later, and the engine stopped): the memory is
        // held in "hold" until the engine's process is there (ReleaseWhenEngineStarts), then given back at once.
        // Only with a managed paging file, only when short, at most 30 s. At the limit, 1 GiB is given back at once
        // (other programs keep room to work) and the limit watched for 3 s: when it does not move, everything is given
        // back and the engine starts as before. Returns a line for the logs.
        public static string GrowPagingFileForEngine(out IDisposable? hold)
        {
            hold = null;
            const ulong Step = 256UL << 20, Margin = 2UL << 30, MaxHeld = 32UL << 30;
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            if (!GlobalMemoryStatusEx(ref status)) return "fichier d'échange : état inconnu";
            ulong need = EngineCommit + Margin, limitBefore = status.TotalPageFile, availBefore = status.AvailPageFile;
            if (availBefore >= need) return $"fichier d'échange : assez de place ({Gb(availBefore)} Go engageables)";
            if (!PagingFileManaged()) return $"fichier d'échange : {Gb(availBefore)} Go engageables, taille fixée à la main : non agrandi";

            var held = new List<IntPtr>();
            var steps = new List<string>();
            ulong heldBytes = 0;
            bool keep = false;
            int failures = 0;
            var clock = Stopwatch.StartNew();
            try
            {
                // What the engine will find once everything held here is given back: the free commit plus what is held.
                while (status.AvailPageFile + heldBytes < need && heldBytes < MaxHeld && clock.ElapsedMilliseconds < 30000)
                {
                    var block = VirtualAlloc(IntPtr.Zero, new UIntPtr(Step), 0x1000 | 0x2000, 0x04); // MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE
                    if (block != IntPtr.Zero)
                    {
                        held.Add(block);
                        heldBytes += Step;
                        if (!GlobalMemoryStatusEx(ref status)) break;
                        continue;
                    }
                    // The limit is reached. Room given back to the other programs, then wait for Windows to grow the file.
                    failures++;
                    for (int i = 0; i < 4 && held.Count > 0; i++)
                    {
                        VirtualFree(held[held.Count - 1], UIntPtr.Zero, 0x8000);
                        held.RemoveAt(held.Count - 1);
                        heldBytes -= Step;
                    }
                    var limit = status.TotalPageFile;
                    bool grew = false;
                    for (int i = 0; i < 12 && !grew; i++)
                    {
                        System.Threading.Thread.Sleep(250);
                        if (GlobalMemoryStatusEx(ref status)) grew = status.TotalPageFile > limit;
                    }
                    steps.Add($"{Gb(status.TotalPageFile)}");
                    if (!grew || failures > 20) break;
                }
                GlobalMemoryStatusEx(ref status);
                keep = held.Count > 0 && status.AvailPageFile + heldBytes >= EngineCommit;
            }
            finally
            {
                if (keep) hold = new CommitHold(held);
                else foreach (var block in held) VirtualFree(block, UIntPtr.Zero, 0x8000); // MEM_RELEASE
            }
            return $"fichier d'échange : {Gb(availBefore)} -> {Gb(status.AvailPageFile + heldBytes)} Go engageables une fois rendus " +
                   $"les {Gb(heldBytes)} Go gardés jusqu'au démarrage du moteur (limite {Gb(limitBefore)} -> {Gb(status.TotalPageFile)} Go, " +
                   $"{clock.ElapsedMilliseconds / 1000.0:0.0} s, {failures} refus" +
                   (steps.Count > 0 ? ", limite après chaque refus : " + string.Join(" / ", steps) : "") + ")" +
                   (keep ? "" : " : toujours trop peu pour le moteur, rien gardé");
        }

        // The memory held for the engine: given back once (Dispose), from any thread.
        private sealed class CommitHold : IDisposable
        {
            private List<IntPtr>? _blocks;
            public CommitHold(List<IntPtr> blocks) { _blocks = blocks; }
            public void Dispose()
            {
                var blocks = System.Threading.Interlocked.Exchange(ref _blocks, null);
                if (blocks != null) foreach (var block in blocks) VirtualFree(block, UIntPtr.Zero, 0x8000);
            }
        }

        // Gives the held memory back as soon as an engine process started after "since" is there (it asks for its
        // memory within a second of starting), when the script has ended, or after 3 minutes at most.
        public static void ReleaseWhenEngineStarts(IDisposable? hold, Process script, DateTime since)
        {
            if (hold == null) return;
            try
            {
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 180000 && !script.HasExited)
                {
                    bool started = false;
                    foreach (var p in Process.GetProcessesByName("kyty_emulator"))
                    {
                        try { started |= p.StartTime >= since; } catch { }
                        finally { p.Dispose(); }
                    }
                    if (started) break;
                    System.Threading.Thread.Sleep(25);
                }
            }
            catch { }
            finally { hold.Dispose(); }
        }

        private static bool PagingFileManaged()
        {
            try
            {
                using var searcher = new System.Management.ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem");
                foreach (System.Management.ManagementObject o in searcher.Get())
                    using (o) if (o["AutomaticManagedPagefile"] is bool managed) return managed;
            }
            catch { }
            return false;
        }

        // One line for the session report: free RAM at launch and the programs holding the most.
        public static string Describe()
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            if (!GlobalMemoryStatusEx(ref status)) return "RAM libre au lancement : inconnue";
            var top = string.Join(", ", TopPrograms(6).Select(t => $"{t.Name} {Gb(t.Bytes)} Go"));
            return $"RAM libre au lancement : {Gb(status.AvailPhys)} Go sur {Gb(status.TotalPhys)} Go ; programmes les plus gourmands : {top}";
        }
    }
}
