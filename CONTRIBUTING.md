# Contributing to C2ML Map Performance Analyser

Thanks for contributing! We use a standard branch + Pull Request workflow for all features, bug fixes, and releases.

## Workflow

1. Fork or clone the repository and create a branch off `main`:
   - Features: `feat/<short-description>`
   - Bug fixes: `fix/<short-description>`
   - Releases: `release/v<major>.<minor>.<patch>`
2. Make your changes and add/update unit tests in `tests/MapPerformanceAnalyser.Tests/`.
3. Verify the build and test suite locally:
   ```powershell
   dotnet build src\MapPerformanceAnalyser.Core\MapPerformanceAnalyser.Core.csproj -c Release
   dotnet run --project tests\MapPerformanceAnalyser.Tests\MapPerformanceAnalyser.Tests.csproj -c Release
   ```
   *(If you have CarX DRO2 + C2ML installed, also build `MapPerformanceAnalyser.sln` to verify the Mod DLL.)*
4. Update `CHANGELOG.md` under `[Unreleased]` or the target version.
5. Push your branch and open a Pull Request against `main` using the PR template.
