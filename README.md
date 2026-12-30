# BioRand 7

[![CI](https://github.com/biorand/re7/actions/workflows/ci.yml/badge.svg)](https://github.com/biorand/re7/actions/workflows/ci.yml) [![contributions welcome](https://img.shields.io/badge/contributions-welcome-brightgreen.svg?style=flat)](https://github.com/biorand/re7/issues)


<p align="center">
    <img src="assets/logo.png" alt="drawing" width="400"/>
</p>
<br>

BioRand 7 is a [cloud randomizer](https://beta-re7.biorand.net/) and mod-generation toolkit for [Resident Evil 7 Biohazard](https://store.steampowered.com/app/418370/Resident_Evil_7_Biohazard/) based on the [BioRand infrastructure](https://github.com/biorand).

This repository contains the .NET randomizer library, command-line tool, tests, and REFramework Lua scripts.

BioRand 7 is a fan-made project and is not affiliated with or endorsed by Capcom. You need a legally owned copy of Resident Evil 7 to use game-derived inputs locally. DLC is optional when generating with Base Game Only enabled.

## Features

- Generates RE7 randomizer output as a patch PAK, Fluffy Mod Manager ZIP, or extracted `natives/` folder.
- Supports seeded generation and JSON configuration profiles.
- Randomizes items, key item locations, item drops, bird cages, starting inventory, inventory stack limits, and crafting recipes.
- Emits an offline HTML key-item spoiler with numbered pickup markers on RE7 floor-plan images.
- Includes weapon stat randomization for damage, ammo capacity, and reload speed.
- Includes enemy randomization options for enemy classes, multipliers, placement, health, speed, damage, and scale.
- Adds REFramework artifacts when features require runtime support.
- Uses embedded and spreadsheet-derived data so behavior can be tested without a local RE7 install.

## Requirements

For players, use the Steam Windows RT/DX12 version of RE7. **Base Game Only (No DLC Required)** is enabled by default and targets installations without DLC. The older `dx11_non-rt` branch is unsupported. The SDK and Git requirements below apply to building the tools yourself.

Base Game Only overrides DLC item and weapon pools, Birthday starting skills, DLC coins, and imported Nightmare Jack variants, even if an older profile or an authored extra-placement row requests them. Normal campaign bosses remain in place. Bird cages retain their original rewards when their replacement table has no eligible base-game entries. Enemy, item, inventory, recipe, and weapon-stat randomization remain available for base-game content; features that need REFramework still require it.

To use the complete DLC catalog, disable Base Game Only and install all DLC on the target game. **Allow DLC Items** remains a separate item-pool preference; it does not replace the installation compatibility setting. Profiles without `base-game-only` default to `true`, so older profiles must explicitly set it to `false` to retain DLC imports. Each generated archive includes `requirements.txt` describing its content mode. Start a new game when changing modes; this does not convert saves or remove assets from a previously installed seed.

Automated compatibility checks cover generation with known DLC source paths removed and audit imported resource references. A full campaign playtest on a clean installation with no DLC mounted is still pending.

## Installing a generated seed

1. Close RE7 and back up your saves before changing an installation. Start a new game for a new seed or changed progression settings.
2. Download the seed's Patch ZIP. It includes all required shared assets. Extract all its contents into the folder containing `re7.exe`, including both patch PAKs when supplied; placing the ZIP there does not install it. Keep the directory structure, including `reframework/autorun/BioRand7.lua`, its `BioRand7/` modules, and `reframework/data/BioRand7/config.json`.
3. When the output includes REFramework scripts, install the RE7 RT version of [REFramework](https://github.com/praydog/REFramework/releases) so its `dinput8.dll` sits next to `re7.exe`. Most randomizer profiles need this runtime, including randomized weapons and extra enemies. The generated ZIP normally supplies the BioRand scripts, not REFramework itself.
4. Alternatively, enable the **Fluffy Mod** ZIP in Fluffy Mod Manager. It also includes the shared assets. Follow the same REFramework requirement. Use one installation method and one seed at a time; disable the old Fluffy seed or remove the previously installed BioRand patch PAKs before switching methods.

Older downloads may still list a separate **Additional Assets** ZIP. Install it alongside an older Patch ZIP or older Fluffy archive that does not include shared assets, or regenerate the seed to get a complete archive. If an installation hangs when entering particular rooms, first check that all files were extracted, the RT/DX12 game version, and that only one BioRand seed is installed. If the hang persists, provide the seed/config, exact room or transition, Fluffy version and `Data/Log.txt` when applicable, and whether the same seed loads using the Patch installation after disabling the Fluffy mod.

When upgrading, disable the previous Fluffy seed or remove its BioRand patch PAKs, including any separately installed asset PAK. Remove its BioRand Lua entrypoint/module directory before installing the replacement, including when the new profile does not require scripts. The local `biorand-re7 generate -o <game folder or pak>` does this itself: it deletes `reframework/autorun/BioRand7.lua`, the `.lua` modules under `reframework/autorun/BioRand7/`, and `config.json` and `spawn_groups.json` under `reframework/data/BioRand7/` unless the new seed ships them. Remove any legacy BioRand managed plugin or autorun script from an older C# installation so two runtimes cannot run together; preserve unrelated mods and plugins. Keep the seed's config, logs, build version, and optional spoilers for support.

To uninstall, disable the Fluffy mod or remove all BioRand patch PAKs supplied by the seed, plus `reframework/autorun/BioRand7.lua`, `reframework/autorun/BioRand7/`, and `reframework/data/BioRand7/`. Remove only files installed by BioRand; do not remove vanilla PAKs or another mod's runtime.

Chapter shuffling is unavailable in public profiles until return routes are validated. Old profiles with it enabled are rejected with an explanation. Generation uses the CSV snapshot embedded in the application by default; the advanced spreadsheet-refresh option is for development and can change an existing seed's results.

## Developer requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Git with [Git LFS](https://git-lfs.com/)
- A local Resident Evil 7 install for local setup/generation. Base Game Only targets a baseline prepared from the base game; DLC imports and standalone DLC mod exports require the corresponding source assets.
- Windows is recommended for game-related workflows

Large embedded assets, including `src/BioRand.RE7/data/silver_birthday_patches.zip`, are stored with Git LFS. Install Git LFS before cloning when possible:

```powershell
git lfs install
```

For an existing clone, fetch the LFS payloads before building or running tests:

```powershell
git lfs pull
```

## Build And Test

From the repository root:

```powershell
dotnet restore .\biorand-re7.sln
dotnet build .\biorand-re7.sln --no-restore
dotnet test .\biorand-re7.sln --no-build --verbosity normal
```

PAK-backed tests require a baseline supplied through `BIORAND_RE7_TEST_PAK` or stored at `%USERPROFILE%\.biorand\biorand-re7.pak`. The test runner can also copy an embedded baseline when available, but that PAK is not tracked in this repository. Without one, run the tests that do not need game data:

```powershell
dotnet test .\biorand-re7.sln --no-build --filter "Category!=RequiresPak"
```

The REFramework runtime also has executable Lua tests, independent of the game and baseline PAK:

```powershell
lua5.4 test/lua/run.lua
```

CI runs these with Lua 5.4.

CI runs the Lua tests, builds Debug and Release, and runs the tests that do not need game data. A Windows job builds Debug and runs those tests too. Another job runs every test in both configurations when the baseline PAK is configured. Pushes to `master` and manually triggered release checks require `BIORAND_RE7_TEST_PAK_URL` and `BIORAND_RE7_TEST_PAK_SHA256`; a run without PAK-backed tests is not release validation. Fork pull requests run only the tests that do not need game data.

The CLI's `generate -o` destination includes its runtime files: `.pak` writes the shared asset PAK and scripts/config beside the PAK, a directory receives the loose game files and runtime, and `.zip` writes the Fluffy archive. Every archive and spoiler of the seed is also written to the working directory, with the logs. `generate` uses the embedded default profile (`data/default-profile.json`) when `-c <profile.json>` is omitted, and reads `~/.biorand/biorand-re7.pak` when `-i` is omitted. `setup` extracts the baseline required for generation.

## Data Workflows

Runtime data is embedded under `src/BioRand.RE7/data/`. Changes there affect generated seeds, not only tests. The spreadsheet tables are refreshed with `update`; the other data files are maintained by hand.

Refresh dynamic CSV data from the [Google Sheets spreadsheets](https://docs.google.com/spreadsheets/d/1YNdX9LWrhh6KDKd8Mx7JpTCMq8XY8u6BfX20YYNx9jk):

```powershell
dotnet run --project .\src\biorand-re7\biorand-re7.csproj -- update
```

## Repository Layout

```text
src/BioRand.RE7/                              Randomizer library: patches, modifiers, services, graph, metadata, models
src/BioRand.RE7/data/                         Embedded data
src/BioRand.RE7/data/reframework/             REFramework Lua autorun scripts
src/biorand-re7/                              Command-line host
test/BioRand.RE7.Tests/                       xUnit tests
test/lua/                                     Lua runtime tests
assets/                                       Project assets and bundled mod assets
```

## Architecture

BioRand 7 shares its architecture with the RE8 and RE9 randomizers and runs on the shared `IntelOrca.Biohazard.BioRand.REE` library. `Re7Randomizer` describes the game, `Re7RandomizerGenerator` generates a seed, and `Re7RandomizerConfigurationDefinition` declares every option.

- Patches (`Patches/`) are always-on changes with no configuration and no randomness.
- Modifiers (`Modifiers/`) do everything else and run in the order given by `ModifierOrders`.
- `DynamicData` is the only reader of the spreadsheet tables.

`ArchitectureInvariantTests` and `RepoHygieneTests` enforce these rules. [AGENTS.md](AGENTS.md) has the details.

## Contributing

Contributions are welcome, especially focused bug fixes, tests, documentation, data corrections, and carefully scoped randomizer improvements.

Start with [CONTRIBUTING.md](CONTRIBUTING.md). For issues, use the existing GitHub templates and attach the randomizer ZIP output when reporting crashes or softlocks. Do not attach full vanilla game PAKs, game install dumps, local credentials, or private files.

## Acknowledgements

BioRand 7 would not be possible without a few amazing people and tools:

- [IntelOrca](https://github.com/IntelOrca)'s [BioRand infrastructure](https://github.com/biorand)
- [Battlezone](https://github.com/seifhassine)'s [REasy](https://github.com/seifhassine/REasy)
- [kagenocookie](https://github.com/kagenocookie)'s [REE Content Editor](https://github.com/kagenocookie/REE-Content-Editor)
- [praydog](https://github.com/praydog)'s [RE Framework](https://github.com/praydog/REFramework)
- [alphaZomega](https://github.com/alphazolam)'s many contributions to RE modding
- [Silver](https://github.com/SilverEzredes)'s spiffy patches for the Jack's 55th Birthday skills

## License

This project is licensed under the [MIT License](LICENSE).
