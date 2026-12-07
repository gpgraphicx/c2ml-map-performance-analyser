# Changelog

All notable changes to **C2ML Map Performance Analyser** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0/).

## [1.0.0] - 2026-12-07

### Added
- **Core Profiling Engine (`MapPerformanceAnalyser.Core`)**
  - `FrameTimeTracker` with rolling FPS, avg ms, 1% / 0.1% lows, jitter, stutter spike log, and ASCII sparkline.
  - `TextureVramEstimator` with BC7/DXT/RGBA32/mipmaps VRAM estimation and NPOT / >2K / uncompressed flags.
  - `PerformanceGrader` scoring maps 0–100 (`S`–`F`) against CarX DRO2 multiplayer budgets with actionable recommendations.
  - `HotspotRecorder` spatial drive profiler with greedy radius clustering for worst-FPS map corners.
  - `ReportExporter` generating JSON, CSV, and self-contained dark-mode HTML dashboards with inline SVG FPS timeline & 2D spatial heatmap.
- **C2ML Mod & ImGui Interface (`C2ML.MapPerformanceAnalyser`)**
  - Main dashboard + 7 sub-pages (`Telemetry`, `Meshes`, `Textures`, `Colliders`, `Lighting`, `Recorder`, `Settings`).
  - Compact standalone floating HUD (`F7`), on-demand deep scene audit (`F8`), and drive recorder toggle (`F9`).
  - Embedded 64×64 PNG mod icon and persistent `Config` settings.
- **Testing & Release Pipeline**
  - Zero-dependency unit test suite (14 tests) + GitHub Actions CI + `scripts/build-release.ps1`.
