# AGENTS.md

RE7 randomizer (Steam RT/DX12) on `IntelOrca.Biohazard.BioRand.REE`. Copy structure from RE8/RE9, not their game logic. Layout and architecture are in README.md.

## Rules

- Patches: always on, no config, no RNG. Optional behaviour is a modifier with its own `ModifierOrders` constant. Order changes every seed.
- Randomness: `context.GetRng(stable key)`, one stream per decision.
- Sheet data only through `Services/DynamicData`. `biorand-re7 update` refreshes `data/*.csv`; commit that alone.
- Options: declare in `Configuration/`, then run `biorand-re7 update-profile`.
- `data/` is embedded, so any change there changes seeds.
- A new Lua module goes in `Re7RandomizerGenerator.REFrameworkScriptPaths`, `RuntimeFiles` and `test/lua/run.lua`.
- Trainer files (`data/lua/shared/biorand_*.lua`) come from `scripts/update-trainer.ps1`; never hand-edit them.
- When `ArchitectureInvariantTests` or `RepoHygieneTests` fail, fix production code.

## Commands

- Build: `dotnet build biorand-re7.sln` (0 warnings).
- Test: `dotnet test test/BioRand.RE7.Tests --filter "Category!=RequiresPak"`. PAK tests read `BIORAND_RE7_TEST_PAK`.
- Lua: `lua test/lua/run.lua`.
- Baseline: `biorand-re7 setup -i <game dir> -o <pak>`, from a vanilla install with all DLC; one baseline serves every profile.
- Seed: `dotnet run --project src/biorand-re7 -- generate -s <seed> -o <out> [--fast-test]`.

## Game hazards

- Combine `ItemDataID` must equal the recipe `ResultItemID`; bad recipe data stops the game loading.
- Keep enemy FSM UIDs. Roaming enemies, bosses, elevators and navmesh are fragile.
- Starting inventory spans the Ethan, Mia and VHS files.
- DLC enemies need the full CH8/CH9 spawn chain; DLC assets need scene-root activation and their dependency closure.
- In game: back up game files and saves first, use save slot 15, never call `chapterJumpRequest` from the title screen.

## Hygiene

Commit source only: no build output, `generated_seeds/`, `docs/`, local config or tokens. Commits are one line.
