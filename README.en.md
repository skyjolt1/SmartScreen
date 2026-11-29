# SmartScreen

[Русский](README.md) · [MIT License](LICENSE)

**Open-source PC monitoring software for the Turing Smart Screen 3.5″ IPS V2 (Revision A).**

SmartScreen displays gaming performance and hardware telemetry on a dedicated 320 × 480 USB screen. It is designed as a lightweight alternative to the original software, with a custom skin engine and prioritized FPS updates, without changing the display firmware.

**Version: 0.0.23 Beta.** Windows x64, C# / .NET 10, WPF, SkiaSharp.

## Skins

<p align="center">
  <img src="Docs/Images/GlassCards.png" alt="GlassCards" width="160">
  <img src="Docs/Images/BenchmarkNeon.png" alt="BenchmarkNeon" width="160">
  <img src="Docs/Images/Porcelain.png" alt="Porcelain" width="160">
  <img src="Docs/Images/DeskClock.png" alt="DeskClock" width="160">
</p>

Previews are rendered by SmartScreen using sample telemetry. Eleven built-in skins include light, dark and landscape designs.

## Features

- FPS, Application FPS, 1% Low, 0.1% Low and a frametime graph powered by PresentMon.
- Adjustable FPS averaging from 50 to 1000 ms in 50 ms increments, optional EMA smoothing, and a 5–50 Hz target update rate.
- CPU/GPU temperatures, load, power and clocks, RAM/VRAM, network traffic and available storage sensors via LibreHardwareMonitor.
- Automatic or manual game process selection; background capture while the game continues producing frames.
- Automatic game/desktop layouts, clock and date.
- **Every skin supports 0°, 90°, 180° and 270°**, including imported skins, with full-canvas adaptation or proportional fit.
- Skin gallery, live preview, ZIP import/export, declarative JSON skins, configurable color thresholds and sensor source selection.
- Optional Revision A brightness control, blanking on Windows lock, session recovery on resume.
- System tray, optional autostart, diagnostics, locally stored preferences and custom skins.

## Compatibility and limitations

| Component | Requirement |
|---|---|
| Display | Turing Smart Screen 3.5″ IPS V2, Revision A |
| USB | VID 1A86, PID 5722, USB35INCHIPSV2, virtual COM port |
| Resolution | 320 × 480; 480 × 320 logical landscape |
| OS | Windows 11 x64 (Windows 10 untested) |
| Runtime | .NET 10 Desktop Runtime x64 |
| Game telemetry | PresentMon 2.3.1 Service SDK |
| Privileged CPU sensors | PawnIO as needed, administrator privileges |

Other display models are out of scope. The original firmware is retained. Measured USB throughput on the test device is about 240–250 KiB/s, or roughly 1.2 seconds for a full frame. SmartScreen sends changed regions rather than continuously repainting the full screen; a 50 Hz target is not a guarantee of 50 physical LCD updates per second.

OUT is displayed FPS; GAME is Application FPS. FG BONUS is available only when supported generated frame types are recognized. NVIDIA DLSS Frame Generation separation is not yet validated. Hypothetical FPS without DLSS Super Resolution cannot be measured from the current rendering mode. Hardware sensor availability varies; missing readings remain unavailable.

## Installation

1. Install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Install [PresentMon 2.3.1](https://github.com/GameTechDev/PresentMon/releases/tag/v2.3.1) for gaming metrics and [PawnIO](https://github.com/namazso/PawnIO.Setup/releases) for privileged CPU sensors if needed.
3. Build from source using the instructions below, or use the installer from [Releases](https://github.com/skyjolt1/SmartScreen/releases). Connect the display with its virtual COM-port driver. Close the original monitor software and other applications using the port.
4. Launch SmartScreen.exe, approve UAC and select a skin, orientation and screen mode.

A portable ZIP is also available; extract the entire archive before launch. The installer checks dependencies but does not silently install them. It is currently unsigned. Do not disable system security features to install it.

## Build from source

Install Git and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows x64.

```powershell
dotnet restore
dotnet build -c Release -p:SmartScreenGui=true -o bin/Alpha023
```

Launch `bin/Alpha023/SmartScreen.exe`. To build the installer after NuGet restore, run `Setup/Build.ps1` in PowerShell.

Console build and regression tests:

```powershell
dotnet build -c Release -o bin/Alpha023Console
.\bin\Alpha023Console\SmartScreen.exe --self-test
.\bin\Alpha023Console\SmartScreen.exe --gui-smoke --rotation 90
.\bin\Alpha023Console\SmartScreen.exe --api-check
```

Optional CSV capture requires the official PresentMon Console executable at `Tools/PresentMon.exe`; it is not tracked in Git. Native capture uses the installed Service SDK.

## Custom skins

A skin is a folder containing `skin.json` and optional images and fonts. The source canvas can be 320 × 480 or 480 × 320. See [Skins](Skins) for examples. Supported elements include text, rectangles, bars, graphs, images and arcs. All skins use the common orientation adapter, so a separate landscape version is optional.

ZIP import is available in the GUI. The archive must contain `skin.json` at its root. User skins are stored in `%LOCALAPPDATA%/SmartScreen/Skins` and settings in `%LOCALAPPDATA%/SmartScreen/settings.json`.

## Project status

First public preview. Version 0.0.23 passed 253 automated tests, including 88 skin/orientation combinations with simulated USB updates. Physical LCD rotation, long-duration stability, brightness control, sleep recovery and NVIDIA FG still require validation. Documentation is bilingual; the current application UI is Russian.

Bug reports and suggestions are welcome through Issues. Include the version, display model and sanitized diagnostics. Do not post personal data.

## License and acknowledgments

SmartScreen source code is [MIT licensed](LICENSE). The Revision A protocol implementation adapts code from Tedd.TuringScreen; the original notice is retained in [Docs/Tedd-LICENSE.txt](Docs/Tedd-LICENSE.txt). Dependencies retain their own licenses: [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), [SkiaSharp](https://github.com/mono/SkiaSharp), [PresentMon](https://github.com/GameTechDev/PresentMon), [.NET](https://github.com/dotnet/runtime) and [PawnIO](https://pawnio.eu/). Additional protocol reference: [turing-smart-screen-python](https://github.com/mathoudebine/turing-smart-screen-python).

Independent project, not affiliated with the hardware manufacturers or companies mentioned above.


