using System;
using System.IO;
using DemonsSoulsPC.App.Models;

namespace DemonsSoulsPC.App.Services
{
    public class SettingsManager
    {
        private readonly string _settingsPath;

        // One settings object per file for the whole launcher. The main window, the launcher, the update check and
        // the installer each make their own SettingsManager: with a cache per instance, one of them saving its stale
        // copy wrote back what another had just changed (a resolution lost after "Ignore this version").
        private static readonly object CacheLock = new object();
        private static readonly System.Collections.Generic.Dictionary<string, AppSettings> Cache =
            new System.Collections.Generic.Dictionary<string, AppSettings>(StringComparer.OrdinalIgnoreCase);

        private AppSettings? _cachedSettings
        {
            get { lock (CacheLock) return Cache.TryGetValue(_settingsPath, out var s) ? s : null; }
            set { lock (CacheLock) { if (value == null) Cache.Remove(_settingsPath); else Cache[_settingsPath] = value; } }
        }

        public SettingsManager(string rootDirectory)
        {
            _settingsPath = Path.Combine(rootDirectory, "Build", "dspc-settings.json");
            try { _settingsPath = Path.GetFullPath(_settingsPath); } catch { }
        }

        public AppSettings Load()
        {
            if (_cachedSettings != null)
                return _cachedSettings;

            if (File.Exists(_settingsPath))
            {
                try
                {
                    var json = File.ReadAllText(_settingsPath);
                    _cachedSettings = Json.Deserialize<AppSettings>(json) ?? new AppSettings();
                    // Older files only have the preset index ("rumble"); make the percent explicit.
                    _cachedSettings.NormalizeRumble();
                    // "Everything" (3) is gone: the engine has no level above 2.
                    if (_cachedSettings.Overlay > 2) _cachedSettings.Overlay = 2;
                    // 0.1.x files: frame rate 0..6 -> 30 / 60 / 120, and their "quality (4K)" choice -> standard.
                    if (_cachedSettings.FpsVersion < 3)
                    {
                        var old = _cachedSettings.Fps;
                        _cachedSettings.Fps = old == 0 ? 0 : old == 6 ? 2 : 1;
                        _cachedSettings.Lighting = 0;
                        _cachedSettings.FpsVersion = 3;
                    }
                    return _cachedSettings;
                }
                catch
                {
                    // An unreadable file (cut short by a crash, or edited by hand): keep it beside the new one, so the
                    // next save does not destroy the game path and the rest without a trace.
                    try { File.Copy(_settingsPath, _settingsPath + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
                    _cachedSettings = new AppSettings();
                    return _cachedSettings;
                }
            }

            _cachedSettings = new AppSettings();
            return _cachedSettings;
        }

        public void Save(AppSettings settings)
        {
            _cachedSettings = settings;
            var directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Written beside, then swapped in: a crash or a full disk mid-write leaves the old file whole. Locked: the
            // update check saves from a background thread while the window may save too, and both use the same .tmp.
            lock (CacheLock)
            {
                var json = Json.Serialize(settings);
                var temp = _settingsPath + ".tmp";
                try
                {
                    File.WriteAllText(temp, json);
                    if (File.Exists(_settingsPath)) File.Replace(temp, _settingsPath, null);
                    else File.Move(temp, _settingsPath);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is PlatformNotSupportedException)
                {
                    // A volume without File.Replace, or a read-only file: the plain write of before.
                    try { File.Delete(temp); } catch { }
                    File.WriteAllText(_settingsPath, json);
                }
            }
        }

        public string GetSettingsPath() => _settingsPath;
    }
}