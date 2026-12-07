# C2ML Map Performance Analyser — Agent & Developer Guide

## 1. Project Overview & Architecture
- **Workspace:** `i:\Projects\C2ML-MapPerformanceAnalyser`
- **Target:** CarX Drift Racing Online 2 (`C2ML` mod loader, Unity `6000.3.28f1`, `.NET 6.0` mod assembly)
- **Projects:**
  - `src/MapPerformanceAnalyser.Core` — Pure `.NET 6.0` library (zero Unity/C2ML dependencies): `FrameTimeTracker`, `TextureVramEstimator`, `PerformanceGrader`, `HotspotRecorder`, `ReportExporter` (JSON/CSV/HTML).
  - `src/MapPerformanceAnalyser.Mod` — Single-DLL C2ML mod (`C2ML.MapPerformanceAnalyser.dll`), compiling `Core` sources directly so `/dev` publishing needs only one DLL.
  - `tests/MapPerformanceAnalyser.Tests` — Zero-dependency `.NET 9.0` unit test runner validating all Core logic offline and in CI.

## 2. Verification (ALWAYS run before committing or opening a PR)
```powershell
dotnet build MapPerformanceAnalyser.sln -c Release -p:NuGetAudit=false; dotnet run --project tests\MapPerformanceAnalyser.Tests\MapPerformanceAnalyser.Tests.csproj -c Release --no-build
```

## 3. Branch, Release & GitHub PR Workflow
Every feature, bug fix, or release MUST follow this workflow:
1. **Dedicated Branch:**
   - Never commit directly to `main` for new work. Branch off `main` using `feat/<slug>`, `fix/<slug>`, or `release/v<major>.<minor>.<patch>`.
2. **Keep Docs Synced:**
   - Update `CHANGELOG.md` and `README.md` (and `Directory.Build.props` `<Version>` for releases).
3. **Verify, Push & Open/Update PR:**
   - Confirm 0 warnings, 0 errors, and 100% passing tests.
   - Commit with conventional commits (`feat: ...`, `fix: ...`, `chore: ...`, `release: v...`).
   - Push to GitHub (`git push -u origin HEAD`) and open a Pull Request against `main` via `gh pr create --base main --title "..." --body "..."`.
   - For public releases, merge the release PR, tag `vX.Y.Z`, run `.\scripts\build-release.ps1`, and upload `dist\C2ML.MapPerformanceAnalyser.dll` to `c2ml.l3g3nd.dev/dev`.

## 4. C2ML Modding Safety Rules
- Always pair every `ImGuiAPI.BeginXxx()` with an unconditional `ImGuiAPI.EndXxx()` outside any `if`.
- Keep `<Private>false</Private>` on all `C2ML.API`, `0Harmony`, and `UnityEngine*` references.
- Never commit proprietary game or loader DLLs (`libs/` and `*.c2m` are gitignored).
- Use `mesh.GetIndexCount(subMesh) / 3` instead of `mesh.triangles` so non-readable GPU-only meshes never throw.
