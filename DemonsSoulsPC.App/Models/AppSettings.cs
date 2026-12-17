using System;
using DemonsSoulsPC.App.Services;

namespace DemonsSoulsPC.App.Models
{
    public class AppSettings
    {
        // Demon’s Souls PC 0.2: graphics, 0 = standard (as on the PS5), 1 = low, 2 = lowest (-Quality of the engine).
        [JsonPropertyName("lighting")]
        public int Lighting { get; set; } = 0;

        // 0.2 (fpsv 3): 0 = 30 (steady), 1 = 60 (the game's own), 2 = up to 120. Files of 0.1.x (fpsv 2: 0 = 30 ...
        // 5 = 60, 6 = no limit) are converted by SettingsManager.
        [JsonPropertyName("fps")]
        public int Fps { get; set; } = 1;

        [JsonPropertyName("fpsv")]
        public int FpsVersion { get; set; } = 3;

        [JsonPropertyName("size")]
        public int Size { get; set; } = 2;

        [JsonPropertyName("fullscreen")]
        public bool Fullscreen { get; set; } = true;

        // Use the game's 21:9 render-space patch when the display is ultrawide.
        [JsonPropertyName("ultrawide")]
        public bool Ultrawide { get; set; } = false;

        [JsonPropertyName("realspeed")]
        public bool RealSpeed { get; set; } = true;

        [JsonPropertyName("speed")]
        public int Speed { get; set; } = 0;

        [JsonPropertyName("overlay")]
        public int Overlay { get; set; } = 0;

        [JsonPropertyName("upscale")]
        public int Upscale { get; set; } = 0;

        [JsonPropertyName("fgmode")]
        public int FrameGenMode { get; set; } = 0;

        [JsonPropertyName("lowlatency")]
        public bool LowLatency { get; set; } = false;

        // Demon's Souls' own image effects (KYTY_GAME_CONVARS), on as on the PS5 (LauncherService.GameConvars).
        [JsonPropertyName("motionblur")]
        public bool MotionBlur { get; set; } = true;

        [JsonPropertyName("vignette")]
        public bool Vignette { get; set; } = true;

        // The game's network check at Continue, Load Game and New Game: on a PC it always fails ("Unable to connect to the server",
        // then "Continue offline"). Skipped by default (cp11_networking_skipNetworkCheckStep).
        [JsonPropertyName("skipnetcheck")]
        public bool SkipNetworkCheck { get; set; } = true;

        // 0.2.2: the goal last picked on the Graphics page (GoalPlanner: 0 custom, 1 smooth, 2 balanced, 3 quiet).
        [JsonPropertyName("goal")]
        public int Goal { get; set; } = 0;

        [JsonPropertyName("fgtarget")]
        public int FrameGenTarget { get; set; } = 2;

        [JsonPropertyName("pad")]
        public int Controller { get; set; } = 0;

        // Preset index used by older builds: 0 = Off, 1 = 40, 2 = 70, 3 = 100, 4 = 150 (percent).
        [JsonPropertyName("rumble")]
        public int Rumble { get; set; } = 2;

        // Vibration strength in percent (0-200); -1 when the file predates it and only "rumble" is known.
        [JsonPropertyName("rumblepct")]
        public int RumblePercent { get; set; } = -1;

        [JsonPropertyName("switchboost")]
        public bool SwitchBoost { get; set; } = true;

        // Installation settings
        [JsonPropertyName("installPath")]
        public string? InstallPath { get; set; }

        [JsonPropertyName("gameDumpPath")]
        public string? GameDumpPath { get; set; }

        [JsonPropertyName("gameVersion")]
        public string? GameVersion { get; set; }

        [JsonPropertyName("gameTitleId")]
        public string? GameTitleId { get; set; }

        [JsonPropertyName("installationManifest")]
        public InstallationManifest? InstallationManifest { get; set; }

        // First run tracking
        // Game language: -1 = follow Windows, else the console language number (ANYPS5_LANGUAGE).
        [JsonPropertyName("language")]
        public int Language { get; set; } = -1;

        // VSync (Vulkan FIFO presentation) instead of immediate presentation: no tearing.
        [JsonPropertyName("vsync")]
        public bool VSync { get; set; } = false;

        // Graphics card the launcher describes and hands to the game: index into the detected
        // adapters, -1 = automatic (the best card, discrete over integrated) - issue #24.
        [JsonPropertyName("gpu")]
        public int Gpu { get; set; } = -1;

        // Runtime options (Advanced page), applied by RuntimeDefaults; unset options keep its defaults.
        [JsonPropertyName("hangWatchdog")]
        public bool HangWatchdog { get; set; } = false;

        [JsonPropertyName("shaderCache")]
        public bool ShaderCache { get; set; } = true;

        [JsonPropertyName("drawPrepTuning")]
        public bool DrawPrepTuning { get; set; } = false;

        // Advanced: the engine prepares every pipeline it has a recipe for at start-up, not only those up to its
        // default video-memory budget (KYTY_PIPELINE_WARMUP_VIDEO_MIB, 393 MiB by default).
        [JsonPropertyName("fullPipelineWarmup")]
        public bool FullPipelineWarmup { get; set; } = false;

        // "Safe GPU mode" of the engine's own launcher (KYTY_COMPUTE_CHAIN=0): no overlapping compute work, for cards that
        // hang (device lost, code 321); about 37% lower frame rate by its author's measures.
        [JsonPropertyName("safeGpu")]
        public bool SafeGpu { get; set; } = false;

        [JsonPropertyName("priority")]
        public string Priority { get; set; } = "abovenormal";

        [JsonPropertyName("cpPriority")]
        public int CpPriority { get; set; } = 2;

        // 0.2.8: play with keyboard and mouse (the engine's layout, -KeyboardMouseControls).
        [JsonPropertyName("keyboardMouse")]
        public bool KeyboardMouse { get; set; } = false;

        [JsonPropertyName("padMotion")]
        public bool MotionControls { get; set; } = false;

        [JsonPropertyName("triggerState")]
        public bool TriggerState { get; set; } = true;

        // Wireless DualSense features (Bluetooth HID audio/haptics) - issue #34
        [JsonPropertyName("dsWirelessSpeaker")]
        public bool DualSenseWirelessSpeaker { get; set; } = true;

        [JsonPropertyName("dsWirelessHaptics")]
        public bool DualSenseWirelessHaptics { get; set; } = true;

        [JsonPropertyName("skipIntro")]
        public bool SkipIntro { get; set; } = false;

        // Set by the setup wizard: the main window picks the best settings for this PC once.
        [JsonPropertyName("applyBestOnStart")]
        public bool ApplyBestOnStart { get; set; } = false;

        // 0.2.3: the launcher opens in a window instead of full screen (the player's last choice: the top-right
        // button, F11, Alt+Enter or the controller's View / Create button).
        [JsonPropertyName("launcherWindowed")]
        public bool LauncherWindowed { get; set; } = false;

        [JsonPropertyName("firstRunComplete")]
        public bool FirstRunComplete { get; set; } = false;

        [JsonPropertyName("lastLaunched")]
        public DateTime? LastLaunched { get; set; }

        // Update settings
        [JsonPropertyName("lastUpdateCheck")]
        public DateTime? LastUpdateCheck { get; set; }

        [JsonPropertyName("ignoredUpdateVersion")]
        public string? IgnoredUpdateVersion { get; set; }

        [JsonPropertyName("autoCheckUpdates")]
        public bool AutoCheckUpdates { get; set; } = true;

        // Vibration strength the game gets: the stored percent, or the old preset index mapped to percent.
        [JsonIgnore]
        public int EffectiveRumblePercent => RumbleSetting.EffectivePercent(RumblePercent, Rumble);

        // Writes both fields after loading, so an older launcher and this build read the same strength.
        public void NormalizeRumble()
        {
            RumblePercent = EffectiveRumblePercent;
            Rumble = RumbleSetting.ToLegacyIndex(RumblePercent);
        }
    }

    public class InstallationManifest
    {
        [JsonPropertyName("installedAt")]
        public DateTime InstalledAt { get; set; }

        [JsonPropertyName("gameVersion")]
        public string GameVersion { get; set; } = "";

        [JsonPropertyName("gameTitleId")]
        public string GameTitleId { get; set; } = "";

        [JsonPropertyName("anyps5Version")]
        public string AnyPs5Version { get; set; } = "";

        [JsonPropertyName("kytyVersion")]
        public string KytyVersion { get; set; } = "";

        [JsonPropertyName("installationPath")]
        public string InstallationPath { get; set; } = "";

        [JsonPropertyName("gameDumpPath")]
        public string GameDumpPath { get; set; } = "";

        [JsonPropertyName("files")]
        public string[] Files { get; set; } = Array.Empty<string>();
    }
}
