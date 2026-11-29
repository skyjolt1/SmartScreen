# SmartScreen
Windows x64, C# .NET 10, SkiaSharp. Preserve original Turing firmware and existing benchmark repo. No editor, per-game profiles or persistent statistics in v1.
Use measured USB throughput 240–250 KiB/s; full frame ~1.2 s. Prioritize dirty regions and latest snapshots. No fake metrics. Missing readings must show --. Do not run redundant hardware tests.
Skin schema is declarative and versioned. Conditional style rules are configurable, first match wins. Extend without coupling skin to sensor libraries.
Current version: 0.0.23 Alpha. WPF GUI, PresentMon native SDK, asynchronous sensor/render/USB pipeline. Keep public documentation free of personal paths, local logs and credentials.

## Mandatory universal orientation contract
Support only Turing 3.5 IPS V2 Revision A. Every built-in and future imported valid skin must be selectable and render in 0/90/180/270 degrees. Rotation is global, independent of selected game/desktop skin. Source JSON must never be mutated by orientation. Use SkinOrientation.Adapt before rendering; map pixels and dirty regions through ScreenRotation; preserve source bindings, priorities and refresh rates. Support both automatic fill adaptation and proportional fit. New widget types must remain compatible with both. Run UniversalSkinTests for all built-in skins and orientations before release. Do not require separate landscape assets for any skin.

