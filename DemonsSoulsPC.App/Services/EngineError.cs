using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DemonsSoulsPC.App.Services
{
    // The engine (KytyPS5) stops on its own errors with exit code 321 (EXIT_HALT in its assert.h): it first writes
    // "--- Error ---", the message (one or more lines), " in <source file>:<line>", then "--- Backtrace ---".
    // This reads that message back from its log and says, for the errors players meet, what to do about them.
    public static class EngineError
    {
        public const int HaltCode = 321;

        private static readonly Regex SourceLine = new Regex(@"^\s*in\s+\S+:\d+\s*$", RegexOptions.Compiled);
        private static readonly Regex OldNvidiaCard = new Regex(@"\bGTX\s*(9\d\d|10\d\d)\b|\bGT\s*10\d\d\b|\bTitan\s*X(p)?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // The message of the engine's last "--- Error ---" block, its lines joined; null when there is none.
        public static string? Extract(IEnumerable<string> lines)
        {
            List<string>? current = null;
            List<string>? last = null;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line == "--- Error ---") { current = new List<string>(); last = current; continue; }
                if (current == null) continue;
                if (line.Length == 0 || line.StartsWith("--- ") || SourceLine.IsMatch(line)) { current = null; continue; }
                if (current.Count < 6) current.Add(line);
            }
            if (last == null || last.Count == 0) return null;
            return string.Join(" ", last);
        }

        // What the player can do about an engine error, in the interface's language; null when nothing is known.
        public static string? Advice(string? error, string? graphicsCards)
        {
            if (string.IsNullOrEmpty(error)) return null;
            if (error!.IndexOf("could not reserve", StringComparison.OrdinalIgnoreCase) >= 0
                && error.IndexOf("direct memory", StringComparison.OrdinalIgnoreCase) >= 0)
                return Loc.T("Windows could not set aside the memory the game needs at start (about 14 GB of RAM and paging file together). Close other programs, and let Windows manage the paging file size: System > About > Advanced system settings > Performance > Advanced > Virtual memory > \"Automatically manage paging file size\", then restart the PC.");
            if (error.IndexOf("vkQueueSubmit failed: -4", StringComparison.OrdinalIgnoreCase) >= 0
                || error.IndexOf("VK_ERROR_DEVICE_LOST", StringComparison.OrdinalIgnoreCase) >= 0)
                return IsOldNvidiaCard(graphicsCards)
                    ? Loc.T("The graphics card stopped responding to the game. GeForce GTX 900 and 10 series cards are not supported by the engine: it needs a Vulkan feature (fragment shader barycentrics) that NVIDIA cards have from the GTX 16 and RTX 20 series on, and a driver update cannot add it.")
                    : Loc.T("The graphics card stopped responding to the game (device lost). Update the graphics driver and remove any GPU overclock. If it happens again, turn on \"Safe GPU mode\" (Advanced page): fewer frames per second, but it can prevent these stops.");
            return null;
        }

        // GeForce GTX 900/10 series (Maxwell, Pascal): no VK_KHR_fragment_shader_barycentric, which the engine needs.
        public static bool IsOldNvidiaCard(string? graphicsCards) =>
            !string.IsNullOrEmpty(graphicsCards) && OldNvidiaCard.IsMatch(graphicsCards);
    }
}
