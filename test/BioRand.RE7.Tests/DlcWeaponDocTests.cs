using System.Text.RegularExpressions;

namespace BioRand.RE7.Tests;

public class DlcWeaponDocTests {
    private static readonly string Root = RepoHygieneTests.FindRepoRoot();

    [Fact]
    public void LabTool_DoesNotCallAnAdapterItInstallsUnavailable() {
        var module = File.ReadAllText(Path.Combine(
            Root, "src", "BioRand.RE7", "data", "reframework", "autorun", "BioRand7", "dlc_weapon_lab.lua"));
        foreach (var adapter in new[] { "dlc_weapon_player", "dlc_gauntlet", "dlc_grenade", "dlc_ch9_throwable", "dlc_ch9_item" })
            Assert.Contains($"require(\"BioRand7/{adapter}\")", module);

        var tool = File.ReadAllText(Path.Combine(Root, "tools", "dlc_weapon_lab.lua"));
        Assert.DoesNotContain("unavailable", tool, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Docs_NameTheTypeThatOwnsTheRuntimeScriptList() {
        var files = new[] { Path.Combine(Root, "AGENTS.md"), Path.Combine(Root, "README.md") };
        var owners = files
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"(\w+)\.REFrameworkScriptPaths")
                .Select(match => $"{Path.GetFileName(file)}: {match.Groups[1].Value}"))
            .ToArray();

        Assert.NotEmpty(owners);
        Assert.All(owners, owner => Assert.EndsWith($": {nameof(Re7RandomizerGenerator)}", owner));
    }
}
