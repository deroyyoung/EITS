# Working on Enterprise IT Simulator

Use a separate branch. Do not write to main or merge without review. For cloud work, use the connected private EITS GitHub repository and start a Claude Code web session on its own branch. For an environment that already has Claude Code:

    git worktree add -b claude-work ../EITS-claude main
    cd ../EITS-claude
    claude

Sign in through Claude Code with your own authorized account. EITS needs no Anthropic key. Do not paste credentials into this project or give the coding agent access to unrelated files, devices or home-network details.

## First task: harden lab imports
Read README.md and docs/PROGRESS.md, then inspect src/Eits.Core/Persistence.cs and the invalid-files test. Find and fix structurally valid but malformed lab JSON that could crash the desktop on open or later during use. Add focused failing-then-passing fixtures. Do not change normal lab files, touch the WPF UI, add runtime dependencies, or broaden scope. Run:

    dotnet run --project tests/Eits.Tests -c Release
    dotnet build EITS.sln -c Release

Commit only related changes to the Claude branch. Summarize cases tested, commands and results. If Windows is unavailable, document that. Keep the simulation offline; never call the real shell or send real packets from the simulator. Review the diff before merging.
