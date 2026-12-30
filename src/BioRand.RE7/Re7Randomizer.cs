using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE;
using IntelOrca.Biohazard.REE.Package;
using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7;

public class Re7Randomizer : IReeRandomizer {
    internal const string TesterTag = "re7:tester";
    internal const string DebuggerTag = "re7:debugger";

    internal static string DefaultInputPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".biorand", "biorand-re7.pak");

    public string Version => VersionHelper.GetGitHash(Assembly.GetExecutingAssembly());
    public string Author => "IntelOrca, Descole & BioRand Team";
    public string GameMoniker => "re7";
    public string? ProcessName => "re7";

    internal ImmutableArray<string> SetupAssetPaths {
        get;
        init {
            field = value;
            if (!value.IsDefaultOrEmpty) {
                _setupPakList = new(() => new PakList(EmbeddedData.PakList.Entries
                    .Concat(value)
                    .Distinct(StringComparer.OrdinalIgnoreCase)));
            }
        }
    } = [];

    private readonly Lazy<PakList>? _setupPakList;

    internal bool FastTest { get; init; }

    public PakList PakList => _setupPakList?.Value ?? EmbeddedData.PakList;

    public ImmutableArray<string> PakExtractFileNamePatterns =>
        [.. BaselinePatterns, .. SetupAssetPaths.Select(path => $"^{Regex.Escape(path)}$")];

    private static readonly ImmutableArray<string> BaselinePatterns = [
        @"natives/.*\.gui\.\d+",
        @"natives/.*\.motfsm2\.\d+",
        @"natives/.*\.msg\.\d+",
        @"natives/.*\.pfb\.\d+",
        @"natives/.*\.scn\.\d+",
        @"natives/.*\.user\.\d+",
        @"natives/.*\.uvar\.\d+",
        @"natives/.*\.rcol\.\d+",
        @"natives/stm/animation/weapon/.*\.motlist\.\d+",
        @"natives/stm/animation/weapon/.*\.motbank\.\d+",
    ];

    // Seeds reference every other DLC file in the player's own DLC PAKs.
    internal static bool IsBaselineFile(string path)
        => BaselinePatterns.Any(pattern => Regex.IsMatch(path, pattern, RegexOptions.IgnoreCase));

    public Task<RandomizerConfigurationDefinition> GetConfigurationDefinitionAsync(RandomizerOptions options)
        => Task.FromResult(Re7RandomizerConfigurationDefinition.Create());

    internal static ImmutableArray<ExportModAttribute> ExportedMods => new Patcher().Mods;

    internal static ModBuilder ExportMod(string inputPath, string name) {
        using var generator = new Re7RandomizerGenerator(
            new Re7Randomizer(),
            new RandomizerInput(),
            new RandomizerOptions { GameInputPath = inputPath },
            new DummyRandomizerProgress()) { ExportingMod = true };
        var modBuilder = new Patcher().ExportMod(generator, name);
        generator.CommitScenes();
        foreach (var (path, data) in generator.GetAdditionalOutputFilesSnapshot().Concat(generator.GetOutputFilesSnapshot())) {
            modBuilder[path] = data;
        }

        return modBuilder;
    }

    internal Action<ImmutableDictionary<string, byte[]>>? CompanionFilesBuilt { get; init; }

    public Task<IReeRandomizerGenerator> CreateGeneratorAsync(
        RandomizerInput input, RandomizerOptions options, IRandomizerProgress progress) {
#if !DEBUG
        if (options.Beta && !options.UserTags.Contains(TesterTag)) {
            throw new RandomizerUserException("The RE7 beta randomizer is currently only available to testers.");
        }
#endif
        if (string.IsNullOrEmpty(options.GameInputPath)) {
            options = new RandomizerOptions {
                GameInputPath = DefaultInputPath,
                Beta = options.Beta,
                UserTags = options.UserTags,
            };
        }

        if (IsEmpty(input.Configuration)) {
            input.Configuration = Re7RandomizerConfigurationDefinition.Create().GetDefault();
        }

        if (FastTest) {
            FastTestPreset.Apply(input.Configuration);
        }

        SetUserConfiguration(input, options);
        return Task.FromResult<IReeRandomizerGenerator>(new Re7RandomizerGenerator(this, input, options, progress));
    }

    private static bool IsEmpty(RandomizerConfiguration configuration)
        => JsonNode.Parse(configuration.ToJson(indented: false)) is not JsonObject { Count: > 0 };

    internal static void SetUserConfiguration(RandomizerInput input, RandomizerOptions options) {
        var fromRequest = input.UserName != null || !options.UserTags.IsEmpty;
#if DEBUG
        if (!fromRequest)
            return;
#endif
        var userName = input.UserName ?? "";
        var specials = new List<string>();
        if (userName.Equals("bawkbasoup", StringComparison.OrdinalIgnoreCase)) {
            specials.Add("bawk");
        }

        var config = input.Configuration;
        if (fromRequest) {
            config["username"] = userName;
        }

        config["tags"] = string.Join(",", options.UserTags);
        config["special"] = string.Join(",", specials);
    }
}
