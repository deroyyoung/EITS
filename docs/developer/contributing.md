# Contributing and branch rules

- Work on a separate branch. Do not commit to `main` or merge without review. (Also see [CLAUDE.md](../../CLAUDE.md) for coding-agent sessions.)
- Keep the simulation offline: never call a real shell, send real packets or reach the internet from the simulator.
- Put logic in `Eits.Core` with an acceptance test in `tests/Eits.Tests/Program.cs`; keep `Eits.Desktop` thin. Add a `--smoke` assertion for new windows or buttons.
- Before asking for review run:
  ```bash
  dotnet run --project tests/Eits.Tests -c Release
  dotnet build EITS.sln -c Release
  ```
  If you cannot run on Windows, say so in the PR.
- Use only invented credentials in code, tests and lab files.
- Update the matching page in `docs/` in the same change (user guide, tutorial and, if a lab changes, its expected outputs), and keep the matching **Help → Tutorials** topic in `src/Eits.Core/StudyCatalog.cs` in sync so the installed app still has every required step. Mark anything not verified on Windows.
- Track status in [docs/PROGRESS.md](../PROGRESS.md).
