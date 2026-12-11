# Demon's Souls PC

PC launcher for **Demon's Souls** (PS5 remake, Bluepoint 2020), from **your own copy** of the game.
Since 0.2 the game runs on **KytyPS5 tuned for Demon's Souls** (the fork by
[chenxiao07](https://github.com/chenxiao07/KytyPS5)): **60 FPS in game** on a recent gaming PC.

> No game files are provided. You need a decrypted PS5 dump of Demon's Souls that you obtained legally.

*Version française : [README.md](README.md).*

## Status (version 0.2.7)

- **Engine**: chenxiao07's KytyPS5. The game is not converted: the engine reads your dump as it is and never changes
  it. Tested: title screen, "Continue" with a save, playing.
- **Performance**: **a steady 60 FPS in game** at 2560 × 1440 on a Ryzen 7 9800X3D + RTX 5070 (1 % low: 58).
  According to chenxiao07: about 60 FPS on an i9-14900K + RTX 5090, 40-60 on an 8 GB card, about 30 on a Steam Deck.
- **Recommended**: 32 GB of RAM and 12 GB of video memory; 16 GB of free disk space (shader caches).
- **Required game versions: PPSA01341 01.007 (recommended, tested) or 01.005.** Other versions (01.000, 01.004…)
  are refused: the engine's optimizations don't apply to them (heavier rendering, more stutter). Update your dump
  with the 01.007 patch.
- **Frame generation** (0.2.2): NVIDIA DLSS 2x to 4x (RTX 40/50) and AMD FSR 3 2x (any card), paced to the screen's
  refresh rate. On a 165 Hz screen: the game runs at up to 82 FPS in 2x (about 70-80 measured on a 9800X3D + RTX 5070),
  so about 150-160 frames shown.
- **Upscaling** (0.2.2): NVIDIA DLSS (Quality to Ultra Performance) and DLAA, AMD FSR 3.
- **Goals** (0.2.2): Smooth, Balanced or Quiet, set for your PC, with the reason for each setting.
- **Full-screen launcher, 100 % controller** (0.2.3): opens full screen (or in a window if you choose), can be used
  entirely with a controller (Xbox, DualSense, DualShock 4…); it is what RecompLauncher's **Play** opens.
- **Fixed in 0.2.4**: shader preparation crashed on 32-thread processors (Ryzen 9 7950X/9950X, Core i9-13900K/14900K…):
  the launcher now runs as 64-bit. After a graphics driver update, the preparation says why it runs again (old and
  new driver version).
- **Fixed in 0.2.5**: 8 antivirus engines out of 70 (BitDefender's engine) flagged the launcher on VirusTotal since
  0.2.2, wrongly. The cause was the libraries embedded in the exe and loaded in memory. The launcher no longer needs
  them (0/70 on VirusTotal); it is now 450 KB.
- **0.2.6**: shader preparation can no longer run twice at once (a launcher updated during the preparation started a
  second one: "Precompile failed (code -1)"). The **Precompile shaders** button (Installation page) closes the
  launcher and opens the preparation window directly.
- **0.2.7**: a shader preparation still running after its launcher closed (update during the preparation) blocked the
  next one at assembly ("Access denied"). It is now stopped when the next one starts, and the launcher always stops
  its preparation when it closes.
- Not yet: online play.

## First launch: shader preparation (required)

On the first **Play**, a "Preparing shaders" window prepares **all** the game's shaders and pipelines for your
graphics card, in every world. Without it the game freezes (sometimes for several seconds) the first time an area or
an effect appears: that was the stutter reported in 0.2.0.

- Two steps: **compiling the pipelines**, then **translating the PS5 shaders** for your PC (the hidden engine, which
  otherwise showed "Preparing shaders" before or during the game).
- Time: **about 40 min** on a Ryzen 7 9800X3D, **1 h 30 to 2 h or more** on a more modest PC; the processor is fully
  loaded.
- **Required**: the game starts only once everything is ready, then by itself. Closing the window stops the
  preparation without starting the game; what is done is kept and the rest resumes at the next launch. If it fails,
  the window offers to try again.
- Needed again only after an engine update or a **graphics driver** update (the cache belongs to the driver).
  Installs prepared in 0.2.0 (quick mode) do a full pass again, keeping what is already done.
- Installation page → **"Precompile shaders"**: the same preparation, started by hand.

## Playing

### With the launcher alone

1. Download `DemonsSoulsPC.exe` from the latest release and run it.
2. Choose the install folder (by default `C:\DemonsSoulsPC`, outside OneDrive): the launcher downloads its runtime
   (55 MB, checked by SHA-256).
3. Point it to your dump folder (the one with `eboot.bin`, `sce_module` and `sce_sys`). It is never changed.
4. Set the display, then **Play**.

Windows SmartScreen may warn on the first launch (unsigned exe): "More info", then "Run anyway".

### Full screen and controller (0.2.3)

- The launcher opens **full screen**. The button at the top right (or **F11**, **Alt+Enter**, the controller's
  **View / Create** button) switches to a window; the choice is kept for next time.
- **With a controller**: D-pad or left stick = move, **A / ×** = select (also opens lists), **B / ○** = back,
  **X / □** = the setting's ⓘ info, **LB / RB** = previous / next page, **Start / Options** = Play, **Y / △** = Quit.
  A gold frame shows the selected setting and a bar at the bottom lists the buttons.
- Xbox controllers (and XInput-compatible ones: SCUF, 8BitDo…), DualSense and DualShock 4 (USB and Bluetooth), read
  only while the launcher is in the foreground; nothing is ever sent to them.

### With RecompLauncher

The repository has a `recomplauncher.json`: RecompLauncher installs the `DemonsSoulsPC-v<version>-Windows-x64.zip`
zip and runs `DemonsSoulsPC.exe --prepare "<dump>"` (runtime + setup, `progress` lines). Its **Play** button runs
`DemonsSoulsPC.exe --launcher` (0.2.3): the launcher opens full screen (or in a window if you chose it), you set what
you want, then **Play**; it hides during the game and closes with it, handing RecompLauncher the game's exit code (its
crash messages still apply). Shader preparation opens on the first launch. A dump in a version other than 01.007 or
01.005 is refused with a message.

### Updating

- **From 0.2.2 to 0.2.6**: automatic; only the launcher changes (same runtime, no new shader preparation).
- **From 0.2.0 / 0.2.1**: automatic; the launcher downloads the 0.2.2 runtime (DLSS, frame generation). Your saves,
  settings and shader caches are kept.
- **From 0.1**: automatic; your saves are carried over (backup copy in `Build\saves-0.1`), the old converted game is
  deleted and your settings are converted.

## Settings

The simplest: pick a **Goal** (Graphics page) and the launcher sets the rest for your PC. The ⓘ bubble gives the
reason for each setting. Changing a setting by hand switches to **Custom**.

| Goal | On a Ryzen 7 9800X3D + RTX 5070 and a 165 Hz screen |
|---|---|
| **Smooth** (most FPS) | frame generation 2x paced to the screen, Reflex, graphics as on PS5 |
| **Balanced** (60 FPS, best picture) | 60 FPS + VSync, NVIDIA DLAA, no frame generation |
| **Quiet** (60 FPS, card at rest) | 60 FPS + VSync, DLSS Quality, "low" graphics |

In this game the **processor** is what mostly limits (about 70 FPS even on a 9800X3D): lowering the graphics or
turning on DLSS/FSR gives few extra FPS. The real gain is frame generation.

| Setting | Effect |
|---|---|
| Frame generation | **NVIDIA DLSS 2x/3x/4x** (RTX 40 for 2x, RTX 50 up to 4x, Reflex included) or **AMD FSR 3 2x** (any recent card). The game runs at "screen refresh ÷ factor" (165 Hz: 2x → 82, 3x → 55, 4x → 41), never below 40; on a 60 Hz screen it adds nothing. No VSync with it: use G-Sync/FreeSync |
| Upscaling | **The game's own**, **NVIDIA DLSS** Quality / Balanced / Performance / Ultra Performance, **DLAA**, or **AMD FSR 3**; output at the window's size. With DLSS on top of NVIDIA frame generation, the latter may turn off at times |
| Graphics | **Standard** (the game as on PS5), **Low** or **Lowest** (shorter shadows and distant detail, smaller textures) |
| Frame rate | **30** (steady), **60** (the game's own, recommended) or **up to 120** (without frame generation) |
| Resolution | 720p to 1440p, and 21:9 (2560 × 1080, 3440 × 1440) |
| Full screen, VSync, FPS counter (F8 in game) | as usual; the counter counts generated frames |

A controller is recommended (supported by the engine); on the keyboard, J/L/K/I = ×/○/□/△.
"Keyboard and mouse" option: W A S D to move (Z Q S D on an AZERTY keyboard), **F7 to turn the camera with the mouse** (F7 again to release it), left / right click = attack / strong attack, E = interact, Space = dodge, Left Shift = guard, Escape = menu.
Saves: `Build\Engine\_SaveData`. Settings: `Build\dspc-settings.json`.

## Command lines

| Command | What it does |
|---|---|
| `DemonsSoulsPC.exe --prepare "<dump>"` | installs or updates the runtime next to the exe, then sets the game up (no window) |
| `DemonsSoulsPC.exe --launcher` | opens the launcher (RecompLauncher's Play button); after the game, it closes with the game's exit code |
| `DemonsSoulsPC.exe --play` | starts the game with the saved settings (shader preparation first if needed) |
| `DemonsSoulsPC.exe --precompile` | full shader preparation (pipelines, then translation), no window (`progress` lines) |
| `DemonsSoulsPC.exe --translate` | only the engine's shader translation (hidden), exit code 0 when done |
| `DemonsSoulsPC.exe --run [options]` | starts the game with the given engine options (`-Width 1920 -Height 1080`, `-Set KYTY_X=1`…), without the preparation; without `-Set`, the shader translation runs before the game |
| `DemonsSoulsPC.exe --remove-game` | removes the setup (the dump is not touched) |

Logs: the `Logs` folder, the one RecompLauncher's report attaches.
- `dspc-summary.log`: the summary of the last game (PC, versions, settings, shaders, FPS per minute, problems the
  engine reported, exit code). Read it first. As RecompLauncher's report sends only one `.log`, this summary is also
  copied at the end of `engine-last.log` and `game-run.log`.
- `engine-last.log`: the main part of the engine's log for the last game.
- `dspc-launch.log` (options passed to the engine), `game-run.log`, `precompile.log`, `setup.log`, `dspc-error.log`.

The Windows user name is hidden in the summary. The engine's full logs are in `Build\Engine\logs` (the last 10 games).

## Building

- Launcher: `MSBuild DemonsSoulsPC.App\DemonsSoulsPC.App.csproj -restore -p:Configuration=Release`
  (.NET Framework 4.8, a single exe: the DLLs are embedded).
- Runtime: `Tools\release\make_runtime.ps1` (takes chenxiao07/KytyPS5's Windows release `v20261121`, commit
  `65433d2e`, without its .cmd scripts or its launcher; adds `SOURCE.txt`, `engine-version.txt`, NVIDIA Streamline
  2.14.16 with DLSS / DLSS-G / Reflex (`-Streamline`) and `amd_fidelityfx_vk.dll` from the FidelityFX SDK 1.1.4
  (`-FidelityFx`)).
- RecompLauncher zip: `Tools\release\make_launcher_zip.ps1 -Version 0.2.7`.
- Icon (original, no image from the game): `Tools\release\make_icon.ps1`.

## Credits and licenses

- **[chenxiao07/KytyPS5](https://github.com/chenxiao07/KytyPS5)**: the engine (KytyPS5 emulator tuned for Demon's
  Souls), distributed unmodified in the runtime under the **GPL-2.0 license** (text in `Build\Engine\LICENSE`, source
  code: link in `Build\Engine\SOURCE.txt`). On your PC the launcher changes two things in it, described in
  `SOURCE.txt`: the "memory savings" mode (turned off: it slowed the game on most 32 GB PCs) and the window title
  ("Demon's Souls PC"). Nothing modified is distributed.
- **NVIDIA Streamline, DLSS, DLSS Frame Generation and Reflex** (MIT license for Streamline, NVIDIA DLSS and Reflex
  licenses included) and **AMD FidelityFX SDK / FSR 3** (MIT license): original redistributable files, in the runtime.
- **[KytyPS5](https://github.com/KytyPS5/KytyPS5) / Kyty** (InoriRus and contributors): the original emulator.
- **[AkiBot](https://github.com/Razoc/AkiBot)** and its upstream
  **[pcportastrobot](https://github.com/imnotsharingmyname/pcportastrobot)**: the launcher this project is based on.
- Demon's Souls belongs to Sony Interactive Entertainment. Unofficial project, not affiliated with Sony, Bluepoint or
  the KytyPS5 authors.
