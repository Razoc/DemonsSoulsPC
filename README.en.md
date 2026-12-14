# Demon's Souls PC

A PC launcher for **Demon's Souls** (PS5 remake, Bluepoint 2020) that runs **your own copy** of the game.
Since 0.2 the game runs on **KytyPS5 tuned for Demon's Souls** (the fork by
[chenxiao07](https://github.com/chenxiao07/KytyPS5)): **60 FPS in game** on a recent gaming PC.

> 🇫🇷 Français : [README.md](README.md)

> No game file is provided. You need a decrypted PS5 dump of Demon's Souls that you obtained legally.

## Status (version 0.2.8)

- **Engine**: KytyPS5 by chenxiao07. The game is not converted: the engine reads your dump as it is and never changes
  it. Tested: title screen, "Continue" with a save, play.
- **Performance**: **steady 60 FPS** at 2560 x 1440 on a Ryzen 7 9800X3D + RTX 5070 (1% low: 58). By chenxiao07:
  ~60 FPS on an i9-14900K + RTX 5090, 40-60 on an 8 GB card, ~30 on a Steam Deck.
- **Recommended**: 32 GB of RAM and 12 GB of video memory; 16 GB of free disk space (shader caches). 16 GB of RAM works
  (the launcher keeps the engine's memory savings on and gives the game less memory), with longer loads.
- **Required game version: 01.007 (recommended, tested) or 01.005**, any region (PPSA01341 Europe, PPSA01342
  America...). Other versions (01.000, 01.004...) are refused: the engine's optimizations do not apply to them. Update
  your dump with the 01.007 patch.
- **Frame generation**: NVIDIA DLSS 2x to 4x (RTX 40/50) and AMD FSR 3 2x (any card), matched to the screen's refresh.
- **Upscaling**: NVIDIA DLSS (Quality to Ultra Performance) and DLAA, AMD FSR 3.
- **Goals**: Smooth, Balanced or Quiet, set for your PC, with the reason for each setting. Cards of 8 GB or less and
  PCs with 16 GB of RAM get lighter graphics automatically.
- **Full-screen launcher, 100% controller**; it is what RecompLauncher's **Play** opens.
- **Keyboard and mouse** (0.2.8, Controller page): see below.
- **Resolutions**: 720p to 1440p, 21:9 (2560 x 1080, 3440 x 1440) and 32:9 (3840 x 1080, 5120 x 1440).
- Not yet: online play.

## First start: shader preparation (required)

On the first **Play**, a "Preparing the shaders" window prepares **every** shader and pipeline of the game for your
graphics card, in every world. Without it the game freezes (sometimes for seconds) the first time an area or an effect
appears.

- Time: **~40 min** on a Ryzen 7 9800X3D, **1.5 to 2 hours or more** on a smaller PC; the processor is fully loaded.
- **Required**: the game starts only when everything is ready, then by itself. Closing the window stops the
  preparation; what is done is kept and the rest continues next time.
- Needed again only after an engine update or a **graphics driver** update.
- Installation page -> **"Precompile the shaders"**: the same preparation, started by hand.

## Playing

### With the launcher alone

1. Download `DemonsSoulsPC.exe` from the latest release and run it.
2. Pick an install folder (default `C:\DemonsSoulsPC`, outside OneDrive): the launcher downloads its runtime (55 MB,
   checked by SHA-256).
3. Pick your dump folder (the one with `eboot.bin`, `sce_module`, `sce_sys`, `levels`...). It is never changed.
4. Set the display, then **Play**.

Windows SmartScreen may warn on the first start (unsigned exe): "More info" then "Run anyway".

### With RecompLauncher

The repository holds a `recomplauncher.json`: RecompLauncher installs the release zip, runs
`DemonsSoulsPC.exe --prepare "<dump>"`, and its **Play** opens the launcher (`--launcher`).

### Keyboard and mouse (0.2.8)

Turn on **Keyboard and mouse** on the Controller page (or in RecompLauncher's settings):

| Key | Action |
|---|---|
| W A S D | move |
| E | action (talk, open, pick up) |
| Space | roll / run |
| R | use item |
| F | two-handed |
| Arrows | switch weapon, item or spell |
| Left / right click | right-hand attacks |
| Shift / Ctrl | left hand (block, parry) |
| Middle click | lock on |
| Escape | menu |
| **F7** | the mouse moves the camera (F7 again frees the mouse) |

A controller still works at the same time.

## If the game closes

- **"could not reserve 13824 MB for guest direct memory"**: Windows' page file is too small. The engine reserves
  13.5 GB at start and uses about 20 GB in play. Set the page file to **System managed size** (Settings > System >
  About > Advanced system settings > Performance > Settings > Advanced > Virtual memory), then restart. The launcher
  warns about it before starting (0.2.8).
- **Code 321 / "device lost"** on cards of 8 GB or less (GTX 1060, 1070...): set Graphics to **Low** or **Lowest**
  and update the graphics driver.
- Anything else: send a report from RecompLauncher, or open an issue with `Logs\dspc-summary.log`.

## FAQ

- **Version 1.04?** Not supported on purpose: the engine is tuned for 1.05 and 1.07. Apply the game's update to your
  dump.
- **Linux / Proton?** Not supported for now (the shader preparation fails under Proton, issue #26).
- **.zar packages?** Not yet: the dump must be an extracted folder.
- **Cheats?** Not provided.

## Credits and licenses

- **[chenxiao07/KytyPS5](https://github.com/chenxiao07/KytyPS5)**: the engine, shipped unmodified in the runtime under
  the **GPL-2.0** (text in `Build\Engine\LICENSE`, source link in `Build\Engine\SOURCE.txt`). On your PC the launcher
  adjusts two things described in `SOURCE.txt`: the memory savings mode (off from 20 GB of RAM) and the window title.
- **NVIDIA Streamline, DLSS, DLSS Frame Generation, Reflex** and **AMD FidelityFX SDK / FSR 3**: original
  redistributable files, in the runtime.
- **[KytyPS5](https://github.com/KytyPS5/KytyPS5) / Kyty** (InoriRus and contributors): the original emulator.
- Demon's Souls belongs to Sony Interactive Entertainment. Unofficial project, not affiliated with Sony, Bluepoint or
  the KytyPS5 authors.
