using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public sealed class ItemPermissionTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DlcAndUnlockablePermissionsAreIndependent(bool allowDlc, bool allowBonus) {
        using var randomizer = TestGenerator.Create(new RandomizerInput {
            Configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
                config["allow-dlc-items"] = allowDlc;
                config["allow-bonus-items"] = allowBonus;
            }),
        }, "unused");

        foreach (var isDlc in new[] { false, true }) {
            foreach (var isBonus in new[] { false, true }) {
                var item = new ItemDefinition {
                    Id = "PermissionTest",
                    Dlc = isDlc ? DlcType.NotAHero : null,
                    IsUnlockable = isBonus,
                };
                Assert.Equal((!isDlc || allowDlc) && (!isBonus || allowBonus),
                    randomizer.GetService<ItemRandomizer>().IsItemAllowed(item));

                item.Tags = ItemDefinition.StoryProgressionTag;
                Assert.False(randomizer.GetService<ItemRandomizer>().IsItemAllowed(item));
            }
        }
    }
}
