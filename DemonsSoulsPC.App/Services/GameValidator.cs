using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DemonsSoulsPC.App.Models;

namespace DemonsSoulsPC.App.Services
{
    public class GameValidator
    {
        private const long MinEbootSize = 30_000_000; // Demon’s Souls: 45.7 MB (01.007.000)
        private const string ExpectedTitleId = "PPSA01341";

        public async Task<GameInfo> ValidateGameDumpAsync(string gamePath)
        {
            var gameInfo = new GameInfo
            {
                Path = gamePath,
                LastValidated = DateTime.Now
            };

            try
            {
                // Check if path exists
                if (!Directory.Exists(gamePath))
                {
                    gameInfo.IsValid = false;
                    gameInfo.ValidationError = Loc.T("Selected folder does not exist.");
                    return gameInfo;
                }

                // Look for eboot.bin
                var ebootPath = Path.Combine(gamePath, "eboot.bin");
                if (!File.Exists(ebootPath))
                {
                    gameInfo.IsValid = false;
                    gameInfo.ValidationError = Loc.T("eboot.bin not found in the selected folder. Please select the game dump root folder (containing eboot.bin).");
                    return gameInfo;
                }

                gameInfo.EbootPath = ebootPath;

                // Check eboot size
                var ebootInfo = new FileInfo(ebootPath);
                gameInfo.EbootSize = ebootInfo.Length;

                if (ebootInfo.Length < MinEbootSize)
                {
                    gameInfo.IsValid = false;
                    gameInfo.ValidationError = $"eboot.bin is too small ({FormatBytes(ebootInfo.Length)}). Expected at least {FormatBytes(MinEbootSize)}. This may be an incomplete dump.";
                    return gameInfo;
                }

                // Read title ID and version from param.sfx or other metadata files
                ReadGameMetadata(gamePath, gameInfo);

                // Validate title ID
                // Other regions are the same game under another title ID: they share the
                // concept ID (10000368), and the title name says Demon’s Souls.
                if (!string.IsNullOrEmpty(gameInfo.TitleId) && gameInfo.TitleId != ExpectedTitleId && !GameSetup.IsDemonsSouls(gamePath))
                {
                    gameInfo.IsValid = false;
                    gameInfo.ValidationError = $"This dump ({gameInfo.TitleId}) does not appear to be Demon’s Souls (PPSA01341 or another region of the same game).";
                    return gameInfo;
                }

                // Only 01.005 and 01.007: the engine's game patches find their code in no other version.
                var versionError = GameFeatures.UnsupportedVersionMessage(gamePath);
                if (versionError != null)
                {
                    gameInfo.IsValid = false;
                    gameInfo.ValidationError = versionError;
                    return gameInfo;
                }

                // A normal extracted dump has a data directory.  A streamed ZArchive dump has
                // app0.zar instead, so do not make users create a meaningless empty data folder
                // just to get through setup.
                var requiredDirs = new[] { "sce_module", "sce_sys" };
                foreach (var dir in requiredDirs)
                {
                    var dirPath = Path.Combine(gamePath, dir);
                    if (!Directory.Exists(dirPath))
                    {
                        gameInfo.IsValid = false;
                        gameInfo.ValidationError = $"Required directory '{dir}' not found in game dump.";
                        return gameInfo;
                    }
                }

                if (!HasGameData(gamePath))
                {
                    gameInfo.IsValid = false;
                    gameInfo.ValidationError = Loc.T("The game data (levels, textures, sound...) was not found in this folder. Choose the whole game folder copied from the PS5 (app0), not a folder with only eboot.bin, sce_module and sce_sys.");
                    return gameInfo;
                }

                gameInfo.IsValid = true;
                gameInfo.ValidationError = null;
                return gameInfo;
            }
            catch (Exception ex)
            {
                gameInfo.IsValid = false;
                gameInfo.ValidationError = $"Validation error: {ex.Message}";
                return gameInfo;
            }
        }

        // Issue #32: a real Demon's Souls dump (app0 copied from the PS5) has its game files directly at its root
        // (characters, levels, textures, sound, ui...), not in a "data" folder. The old check only accepted
        // "data" or "app0.zar", so it refused valid dumps.
        // Must return true when the folder holds the game's data, false for a folder with only
        // eboot.bin + sce_module + sce_sys (an incomplete copy).
        internal static bool HasGameData(string gamePath)
        {
            // The layouts accepted until now stay accepted.
            if (Directory.Exists(Path.Combine(gamePath, "data")) || File.Exists(Path.Combine(gamePath, "app0.zar")))
                return true;

            // Folders of the game's own data at the root of app0 (seen in 01.007, EU PPSA01341 and US PPSA01342).
            // A few of them are enough:
            // a stray extra folder (such as a "decrypted" copy of the executables) must not pass for game data.
            int found = GameDataFolders.Count(name => Directory.Exists(Path.Combine(gamePath, name)));
            return found >= MinGameDataFolders;
        }

        private static readonly string[] GameDataFolders =
            { "levels", "textures", "sound", "ui", "coredata", "characters", "models", "materials" };
        private const int MinGameDataFolders = 4;

        private static (string, string) SetupParam(string gamePath)
        {
            try { return GameSetup.ReadParam(gamePath); } catch { return ("", ""); }
        }

        private void ReadGameMetadata(string gamePath, GameInfo gameInfo)
        {
            try
            {
                var (titleId, version) = SetupParam(gamePath);
                if (!string.IsNullOrEmpty(titleId)) gameInfo.TitleId = titleId;
                if (!string.IsNullOrEmpty(version)) gameInfo.Version = version;

                // Try to read from param.sfx
                var paramPath = Path.Combine(gamePath, "param.sfx");
                if (File.Exists(paramPath))
                {
                    var content = File.ReadAllText(paramPath);
                    ParseParamSfx(content, gameInfo);
                }

                // Try to read from sce_sys/param.sfo (PS4/PS5 format)
                var sfoPath = Path.Combine(gamePath, "sce_sys", "param.sfo");
                if (File.Exists(sfoPath) && string.IsNullOrEmpty(gameInfo.TitleId))
                {
                    // Binary format, would need proper parsing
                    // For now, we'll use the folder name or param.sfx
                }

                // Fallback: try to extract from folder name
                if (string.IsNullOrEmpty(gameInfo.TitleId))
                {
                    var folderName = Path.GetFileName(gamePath);
                    if (folderName.StartsWith("PPSA", StringComparison.OrdinalIgnoreCase))
                    {
                        gameInfo.TitleId = folderName.Substring(0, 9).ToUpperInvariant();
                    }
                }
            }
            catch
            {
                // Ignore metadata read errors
            }
        }

        private void ParseParamSfx(string content, GameInfo gameInfo)
        {
            // param.sfx is typically a simple key=value format
            var lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var parts = line.Split(new[] { '=' }, 2);
                if (parts.Length == 2)
                {
                    var key = parts[0].Trim();
                    var value = parts[1].Trim();

                    if (key.Equals("TITLE_ID", StringComparison.OrdinalIgnoreCase))
                        gameInfo.TitleId = value;
                    else if (key.Equals("VERSION", StringComparison.OrdinalIgnoreCase))
                        gameInfo.Version = value;
                }
            }
        }

        public static string FormatBytes(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            double size = bytes;
            while (size >= 1024 && i < suffixes.Length - 1)
            {
                size /= 1024;
                i++;
            }
            return $"{size:F1} {suffixes[i]}";
        }
    }
}
