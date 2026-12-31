using BioRand.RE7.Commands;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;

namespace BioRand.RE7.Tests;

public class DefaultProfileTests {
    private static string ProfilePath => Path.Combine(
        RepoHygieneTests.FindRepoRoot(), "src", "BioRand.RE7", "data", DefaultProfile.FileName);

    private static string ProfileJson => File.ReadAllText(ProfilePath, Encoding.UTF8);

    private static string EditProfile(Action<JsonObject> edit) {
        var profile = JsonNode.Parse(ProfileJson)!.AsObject();
        edit(profile);
        return profile.ToJsonString();
    }

    private static List<string> Validate(string profileJson)
        => DefaultProfile.Validate(Re7RandomizerConfigurationDefinition.CreateDeclared(), profileJson);

    [Fact]
    public void Profile_HoldsAValidValueForEveryDeclaredOptionAndNothingElse() {
        var problems = Validate(ProfileJson);

        Assert.True(problems.Count == 0,
            "data/default-profile.json is out of step with Re7RandomizerConfigurationDefinition. " +
            "Run `biorand-re7 update-profile`, or fix the value by hand:" + Environment.NewLine +
            string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Profile_IsWhatUpdateProfileWrites() {
        var rebuilt = DefaultProfile.Build(
            Re7RandomizerConfigurationDefinition.CreateDeclared(), ProfileJson, out var changes);

        Assert.Empty(changes);
        Assert.True(rebuilt == ProfileJson,
            "data/default-profile.json is not in the form `biorand-re7 update-profile` writes. Run it.");
    }

    [Fact]
    public void EmbeddedProfile_IsTheFileInTheRepository()
        => Assert.Equal(ProfileJson, Encoding.UTF8.GetString(EmbeddedData.GetFile(DefaultProfile.FileName)));

    [Fact]
    public void EveryDeclaredDefault_IsValidForItsOwnOption() {
        var problems = Re7RandomizerConfigurationDefinition.CreateDeclared().AllItems
            .Select(item => (item.Id, Problem: DefaultProfile.Check(item, JsonSerializer.SerializeToElement(item.Default))))
            .Where(x => x.Problem != null)
            .Select(x => $"{x.Id}: declared default {x.Problem}")
            .ToArray();

        Assert.True(problems.Length == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Validate_ReportsAMissingOption() {
        var problems = Validate(EditProfile(profile => profile.Remove("random-enemies")));

        Assert.Equal(["random-enemies: missing from the profile"], problems);
    }

    [Fact]
    public void Validate_ReportsAKeyThatIsNoLongerAnOption() {
        var problems = Validate(EditProfile(profile => profile["shuffle-chapters"] = false));

        Assert.Equal(["shuffle-chapters: not a declared option"], problems);
    }

    [Theory]
    [InlineData("random-enemies", "1", "random-enemies: is 1, expected true or false")]
    [InlineData("random-enemies", "\"true\"", "random-enemies: is \"true\", expected true or false")]
    [InlineData("extra-enemy-amount", "true", "extra-enemy-amount: is true, expected a number")]
    [InlineData("extra-enemy-amount", "\"0.5\"", "extra-enemy-amount: is \"0.5\", expected a number")]
    [InlineData("extra-enemy-amount", "1.01", "extra-enemy-amount: is 1.01, above the maximum 1")]
    [InlineData("extra-enemy-amount", "-0.01", "extra-enemy-amount: is -0.01, below the minimum 0")]
    [InlineData("start-chapter", "3", "start-chapter: is 3, expected one of: ")]
    [InlineData("start-chapter", "\"Nowhere\"", "start-chapter: is \"Nowhere\", expected one of: ")]
    public void Validate_ReportsAWrongTypeOrAnOutOfRangeValue(string id, string value, string expected) {
        var problems = Validate(EditProfile(profile => profile[id] = JsonNode.Parse(value)));

        Assert.StartsWith(expected, Assert.Single(problems), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_AcceptsBothEndsOfARange() {
        var item = Re7RandomizerConfigurationDefinition.CreateDeclared().AllItems.Single(i => i.Id == "extra-enemy-amount");

        Assert.Empty(Validate(EditProfile(profile => profile[item.Id!] = item.Min)));
        Assert.Empty(Validate(EditProfile(profile => profile[item.Id!] = item.Max)));
    }

    [Fact]
    public void Check_RejectsAnOptionTypeItDoesNotKnow() {
        var item = new GroupItem { Id = "new-option", Type = "colour", Default = "red" };

        Assert.Contains("cannot check", DefaultProfile.Check(item, JsonSerializer.SerializeToElement("red")));
    }

    [Fact]
    public void UpdateProfile_AddsResetsAndRemovesAndKeepsValidValues() {
        var declared = Re7RandomizerConfigurationDefinition.CreateDeclared().AllItems.ToDictionary(i => i.Id!);
        var kept = !(bool)declared["random-enemies"].Default!;
        var root = Directory.CreateTempSubdirectory("biorand-re7-profile-").FullName;
        try {
            var path = Path.Combine(root, DefaultProfile.FileName);
            File.WriteAllText(path, EditProfile(profile => {
                profile["random-enemies"] = kept;
                profile.Remove("start-chapter");
                profile["extra-enemy-amount"] = 7;
                profile["shuffle-chapters"] = true;
            }));

            var changes = UpdateProfileCommand.Rewrite(path);

            var written = File.ReadAllText(path);
            Assert.Empty(Validate(written));
            Assert.Equal([
                $"start-chapter: added as \"{declared["start-chapter"].Default}\"",
                $"extra-enemy-amount: reset to {JsonSerializer.Serialize(declared["extra-enemy-amount"].Default)}",
                "shuffle-chapters: removed",
            ], changes);
            using var profile = JsonDocument.Parse(written);
            Assert.Equal(kept, profile.RootElement.GetProperty("random-enemies").GetBoolean());
            Assert.Equal(declared.Keys, profile.RootElement.EnumerateObject().Select(p => p.Name));

            Assert.Empty(UpdateProfileCommand.Rewrite(path));
            Assert.Equal(written, File.ReadAllText(path));
        } finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void UpdateProfile_LeavesTheRepositoryProfileAsItIs() {
        var root = Directory.CreateTempSubdirectory("biorand-re7-profile-").FullName;
        try {
            var path = Path.Combine(root, DefaultProfile.FileName);
            File.Copy(ProfilePath, path);

            Assert.Empty(UpdateProfileCommand.Rewrite(path));

            Assert.Equal(File.ReadAllBytes(ProfilePath), File.ReadAllBytes(path));
        } finally { Directory.Delete(root, true); }
    }
}
