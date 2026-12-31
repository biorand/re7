using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using System.IO.Compression;
using System.Text;

namespace BioRand.RE7.Tests;

public class TrainerDeploymentTests {
    private static readonly (string Path, string Embedded)[] DebugArtifacts = [
        (Re7RandomizerGenerator.DevLuaPath, "lua/shared/biorand_dev.lua"),
        (Re7RandomizerGenerator.TrainerLuaPath, "lua/shared/biorand_trainer.lua"),
    ];

    private static Re7RandomizerGenerator CreateGenerator(bool withRuntime, bool beta) {
        var input = new RandomizerInput {
            Seed = TestGenerator.DefaultSeed,
            Configuration = TestArchives.Configuration(withRuntime),
        };
        var options = new RandomizerOptions {
            GameInputPath = "",
            Beta = beta,
            UserTags = beta ? [Re7Randomizer.TesterTag] : [],
        };
        return new Re7RandomizerGenerator(new Re7Randomizer(), input, options, new DummyRandomizerProgress());
    }

    private static string[] ZipEntryNames(byte[] zip) {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        return [.. archive.Entries.Select(entry => entry.FullName)];
    }

    [Fact]
    public void BetaSeed_ShipsTheEmbeddedTrainerAndDevToolByteForByte() {
        using var generator = CreateGenerator(withRuntime: true, beta: true);
        var archives = TestArchives.Build(generator);

        Assert.True(generator.DebugArtifacts);
        Assert.All(DebugArtifacts, artifact => {
            var embedded = EmbeddedData.GetFile(artifact.Embedded);
            Assert.Equal(embedded, generator.CompanionFiles[artifact.Path]);
            Assert.Contains(artifact.Path, ZipEntryNames(archives.Patch));
            Assert.Contains(artifact.Path, ZipEntryNames(archives.Fluffy));
        });
    }

    [Fact]
    public void SeedOutsideBeta_ShipsTheTrainerAndDevToolOnlyInDebugBuilds() {
        using var generator = CreateGenerator(withRuntime: true, beta: false);
        generator.BuildOutput();
        var shipped = generator.CompanionFiles.Keys.ToArray();

#if DEBUG
        Assert.True(generator.DebugArtifacts);
        Assert.All(DebugArtifacts, artifact => Assert.Contains(artifact.Path, shipped));
#else
        Assert.False(generator.DebugArtifacts);
        Assert.All(DebugArtifacts, artifact => Assert.DoesNotContain(artifact.Path, shipped));
#endif
    }

    [Fact]
    public void SeedWithoutRuntime_ShipsNoTrainerAndRetiresAnInstalledOne() {
        var root = Directory.CreateTempSubdirectory("biorand-re7-trainer-").FullName;
        try {
            var installed = DebugArtifacts.Select(artifact => Path.GetFullPath(Path.Combine(root, artifact.Path))).ToArray();
            foreach (var path in installed) {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "earlier seed");
            }

            using var generator = CreateGenerator(withRuntime: false, beta: true);
            generator.BuildOutput();

            Assert.All(DebugArtifacts, artifact => Assert.DoesNotContain(artifact.Path, generator.CompanionFiles.Keys));
            Assert.Equal(installed.Order(), Re7RandomizerApp.FindRetiredRuntimeFiles(generator.CompanionFiles, root).Order());
        } finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void EmbeddedTrainer_HasTheRe7Backend() {
        var trainer = Encoding.UTF8.GetString(EmbeddedData.GetFile("lua/shared/biorand_trainer.lua"));
        var dev = Encoding.UTF8.GetString(EmbeddedData.GetFile("lua/shared/biorand_dev.lua"));

        Assert.Contains("BACKEND_RE7.get_player_transform", trainer, StringComparison.Ordinal);
        Assert.Contains("IS_RE7", dev, StringComparison.Ordinal);
    }
}
