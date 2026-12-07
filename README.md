# C2ML Map Performance Analyser

An open-source in-game **Map Performance Analyser** mod for **CarX Drift Racing Online 2**, built for the **C2ML (CarX 2 Mod Loader)** ecosystem.

Designed for custom track builders and players to diagnose FPS drops, stutter spikes, draw-call bottlenecks, VRAM/texture issues, and heavy physics colliders directly in-game — and export shareable **HTML, JSON, and CSV** performance reports.

---

## Features

- **Real-Time Frame-Time Telemetry**
  - Instant FPS, rolling average FPS, **1% Low** and **0.1% Low** FPS, average frame time (ms), frame-time jitter (StdDev), and managed heap size.
  - Configurable **stutter spike detector** with timestamped spike log + world coordinates `(X, Y, Z)` and ASCII sparkline.
  - Optional compact **Floating HUD** (`BeginWindow`) toggleable via `F7`.
- **On-Demand Deep Map Audit (`F8`)** *(0 FPS overhead while driving)*
  - **S–F Performance Grade & 0–100 Score** calibrated for CarX DRO2 60+ FPS multiplayer budgets.
  - **Meshes & Draw Calls:** Total triangles, vertices, active renderers, shadow casters, shader/material breakdown, `LODGroup` coverage %, and filterable Top 25 heaviest meshes (All / Shadow Casters / Missing LOD).
  - **Textures & VRAM:** Estimated GPU VRAM (BC7, DXT1/DXT5, RGBA32, mipmaps), plus automatic flags for **Non-Power-Of-Two (NPOT)**, **Uncompressed**, and **Oversized (>2K)** textures.
  - **Colliders & Physics:** `MeshCollider` vs primitive collider breakdown, total `MeshCollider` triangles, Convex vs Concave counts, and Top 25 heaviest physics colliders.
  - **Lighting & Environment:** Active realtime lights, shadow-casting lights, Terrains, ParticleSystems, and UI Canvases.
- **Spatial Drive Hotspot Recorder (`F9`)**
  - Records FPS, frame time, and world coordinates while driving a lap, clustering the worst-FPS map corners so track builders know *exactly* where frame drops happen.
- **1-Click Shareable Report Export**
  - Exports to `C2ML\Reports\MapPerformanceAnalyser\`:
    - **Standalone Dark-Mode HTML Dashboard** (inline SVG FPS timeline + 2D top-down track FPS heatmap + scorecard + top offender tables)
    - **JSON** (machine-readable full audit + drive session)
    - **CSV** (raw spatial drive samples)

---

## Default Keybinds

All keybinds can be customized inside C2ML's **Keybinds** tab:

| Key | Action |
|---|---|
| `F5` | Open C2ML Menu (built-in loader keybind) |
| `F7` | Toggle Compact Floating Performance HUD |
| `F8` | Run Deep Map Audit |
| `F9` | Start / Stop Spatial Drive Recorder |

---

## Building from Source

### Prerequisites
- **.NET 9 SDK** (or .NET 6+ SDK with `net6.0` targeting pack)
- **CarX Drift Racing Online 2** with **C2ML** installed (`C2ML\core\C2ML.API.dll`, `0Harmony.dll`)
- Unity 6000.3.28 base libraries (automatically discovered from `C2ML\cache\unity-libs\`, or local Unity `6000.3.28f1` install, or dropped into `libs/`)

### Build & Test
```powershell
# Build Core, Mod DLL, and Tests
dotnet build MapPerformanceAnalyser.sln -c Release

# Run unit tests (zero external dependencies)
dotnet run --project tests\MapPerformanceAnalyser.Tests\MapPerformanceAnalyser.Tests.csproj -c Release --no-build

# Package single-DLL release artifact in dist/
.\scripts\build-release.ps1
```

If your game is installed in a custom location, set the `CARX2_DIR` environment variable or pass `/p:CarX2Dir="D:\Path\To\CarX Drift Racing Online 2"`.

---

## Publishing on C2ML

The compiled mod (`dist\C2ML.MapPerformanceAnalyser.dll`) is a **single self-contained DLL** with zero extra runtime dependencies.

1. Run `.\scripts\build-release.ps1` to generate `dist\C2ML.MapPerformanceAnalyser.dll`.
2. Upload the DLL on [`c2ml.l3g3nd.dev/dev`](https://c2ml.l3g3nd.dev) to encrypt it as a `.c2m` package (use **Test version** first, then **Promote to active** for public release).

---

## Contributing & PR Workflow

All features, fixes, and releases follow a branch + Pull Request workflow against `main`. See [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) for details.

## License

MIT — see [LICENSE](LICENSE).
