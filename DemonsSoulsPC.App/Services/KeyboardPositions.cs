using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DemonsSoulsPC.App.Services
{
    // The engine's keyboard and mouse layout (run-windows.ps1 -KeyboardMouseControls) names letters, which the engine
    // reads as typed characters: on a French AZERTY keyboard "W A S D" are scattered (W bottom left, A top left)
    // instead of under the left hand. A player found it on the first test (ZQSD expected, only WASD moved).
    // The letters are given here by their place on a US keyboard and turned into the letters this PC's keyboard has
    // at those places (AZERTY: W -> Z, A -> Q; QWERTZ: unchanged): the layout then sits where every PC game puts it.
    public static class KeyboardPositions
    {
        // The engine's own layout (run-windows.ps1, -KeyboardMouseControls), in its order. -KeyboardMouseBindings
        // replaces it whole: a custom layout must name every control once, each key once.
        private static readonly string[] EngineLayout =
        {
            "Cross=E", "Circle=Space", "Square=R", "Triangle=F",
            "L1=Left Shift", "L2=Left Ctrl", "L3=X",
            "R1=Mouse:Left", "R2=Mouse:Right", "R3=Mouse:Middle", "Options=Escape",
            "Up=Up", "Down=Down", "Left=Left", "Right=Right",
            "TouchPad=Tab", "TouchPadRight=Backspace",
            "LeftStickUp=W", "LeftStickDown=S", "LeftStickLeft=A", "LeftStickRight=D",
        };

        // Scan codes of the US keyboard's letter keys (set 1): the physical keys, whatever the layout prints on them.
        private static readonly Dictionary<char, uint> UsScanCodes = new Dictionary<char, uint>
        {
            ['Q'] = 0x10, ['W'] = 0x11, ['E'] = 0x12, ['R'] = 0x13, ['T'] = 0x14, ['Y'] = 0x15, ['U'] = 0x16, ['I'] = 0x17, ['O'] = 0x18, ['P'] = 0x19,
            ['A'] = 0x1E, ['S'] = 0x1F, ['D'] = 0x20, ['F'] = 0x21, ['G'] = 0x22, ['H'] = 0x23, ['J'] = 0x24, ['K'] = 0x25, ['L'] = 0x26,
            ['Z'] = 0x2C, ['X'] = 0x2D, ['C'] = 0x2E, ['V'] = 0x2F, ['B'] = 0x30, ['N'] = 0x31, ['M'] = 0x32,
        };

        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);
        private const uint MapScanToVirtualKey = 1; // MAPVK_VSC_TO_VK

        // The letter this PC's keyboard has where a US keyboard has the given one; the same letter when it cannot tell.
        public static char LetterAt(char usLetter, Func<uint, uint> scanToVirtualKey)
        {
            if (!UsScanCodes.TryGetValue(usLetter, out var scan)) return usLetter;
            uint vk = scanToVirtualKey(scan);
            return vk >= 'A' && vk <= 'Z' ? (char)vk : usLetter;
        }

        // The base64 JSON for run-windows.ps1 -KeyboardMouseBindings when this keyboard is not laid out as the engine
        // expects (AZERTY...), null when the engine's own layout already sits right (QWERTY, QWERTZ) or cannot be moved.
        public static string? BindingsForThisKeyboard()
        {
            try
            {
                var layout = GetKeyboardLayout(0);
                return BindingsFor(scan => MapVirtualKeyEx(scan, MapScanToVirtualKey, layout));
            }
            catch { return null; }
        }

        public static string? BindingsFor(Func<uint, uint> scanToVirtualKey)
        {
            bool moved = false;
            var bindings = new List<string>();
            foreach (var binding in EngineLayout)
            {
                var parts = binding.Split(new[] { '=' }, 2);
                var key = parts[1];
                if (key.Length == 1 && UsScanCodes.ContainsKey(key[0]))
                {
                    var letter = LetterAt(key[0], scanToVirtualKey).ToString();
                    if (letter != key) moved = true;
                    key = letter;
                }
                bindings.Add(parts[0] + "=" + key);
            }
            if (!moved) return null;
            // Each key once, as the engine's script requires; else its own layout, as before.
            var keys = bindings.Select(b => b.Split(new[] { '=' }, 2)[1]).ToList();
            if (keys.Distinct(StringComparer.Ordinal).Count() != keys.Count) return null;
            var json = "[" + string.Join(",", bindings.Select(b => "\"" + b + "\"")) + "]";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }
    }
}
