using BioRand.RE7.Services;
using Enums.app;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class WalkthroughServiceTests {
    [Fact]
    public void RenderHtml_RendersAllWalkthroughSectionsAndEscapesHtml() {
        var service = new WalkthroughService();
        service.RecordKeyItemHints([
            new KeyItemHint(
                3,
                "Hatch Key",
                "FloorDoorKey",
                1,
                "Dinner Table",
                "Main House",
                "natives/stm/early.scn.20",
                new Guid("25295cda-b1c6-428b-47c7-fa9b4bcdaf61"),
                1.25f,
                -2.5f,
                3f),
        ]);

        service.RecordStartingInventory(MainCampaignCharacter.Ethan, [
            ("Handgun_M19", "M19 Handgun", 1),
            ("HandgunBullet", "Handgun <Ammo>", 20),
            ("HandgunBullet", "Handgun <Ammo>", 10),
        ]);
        service.RecordStartingInventory(MainCampaignCharacter.Mia, [
            ("Knife", "Survival Knife", 1),
        ]);

        var keptGuid = new Guid("11111111-1111-1111-1111-111111111111");
        var overwrittenGuid = new Guid("22222222-2222-2222-2222-222222222222");
        service.RecordWeaponPlacement(
            "natives/stm/environment/scene/chapter3/c03_mainhouse1fhall.scn.20",
            keptGuid,
            3,
            "Shotgun_M37",
            "M37 <Shotgun>",
            "Weapon chest",
            "Hall & Balcony",
            1.5f,
            2.5f,
            -3.5f);
        service.RecordWeaponPlacement(
            "natives/stm/environment/scene/chapter3/c03_mainhouse1fhall.scn.20",
            overwrittenGuid,
            3,
            "Magnum",
            "44 MAG",
            "Item replacement",
            "Overwritten spot",
            0f,
            0f,
            0f);
        service.RemoveWeaponPlacement(
            "natives/stm/environment/scene/chapter3/c03_mainhouse1fhall.scn.20",
            overwrittenGuid);

        service.RecordWeaponStatRoll(
            WeaponID.Handgun_M19,
            "M19 <Handgun>",
            "Damage 1.4x, Ammo capacity 0.8x (7 -> 6)",
            [
                new WalkthroughStatEntry("Damage", "1.4x"),
                new WalkthroughStatEntry("Ammo capacity", "0.8x (7 -> 6)"),
            ]);

        service.RecordBossHealth("MiaChainsaw", "Mia Winters (Chainsaw)", "Health", 2300, 3100.4f);
        service.RecordBossHealth("JackMutated", "Jack Baker (Mutated)", "Eye 1", 1600, 2100f);
        service.RecordBossHealth("JackMutated", "Jack Baker (Mutated)", "Final Eye", 1500, 1850f);

        Assert.True(service.HasContent);
        var html = service.RenderHtml(35825);

        Assert.Contains("Key Item Spoiler Maps (Seed 35825)", html);
        Assert.Contains("href=\"#key-items\"", html);
        Assert.Contains("href=\"#starting-inventory\"", html);
        Assert.Contains("href=\"#weapon-placements\"", html);
        Assert.Contains("href=\"#weapon-stats\"", html);
        Assert.Contains("href=\"#boss-health\"", html);

        Assert.Contains("id=\"starting-inventory\"", html);
        Assert.Contains("Ethan", html);
        Assert.Contains("Mia", html);
        Assert.Contains("M19 Handgun", html);
        Assert.Contains("Handgun &lt;Ammo&gt;", html);
        Assert.Contains("x30", html);

        Assert.Contains("id=\"weapon-placements\"", html);
        Assert.Contains("Chapter 3", html);
        Assert.Contains("M37 &lt;Shotgun&gt;", html);
        Assert.Contains("Weapon chest", html);
        Assert.Contains("Hall &amp; Balcony", html);
        Assert.DoesNotContain("44 MAG", html);

        Assert.Contains("id=\"weapon-stats\"", html);
        Assert.Contains("M19 &lt;Handgun&gt;", html);
        Assert.Contains("Damage 1.4x, Ammo capacity 0.8x (7 -&gt; 6)", html);

        Assert.Contains("id=\"boss-health\"", html);
        Assert.Contains("Mia Winters (Chainsaw)", html);
        Assert.Contains("3,100 HP", html);
        Assert.Contains("Base: 2,300 HP", html);
        Assert.Contains("Jack Baker (Mutated)", html);
        Assert.Contains("Eye 1", html);
        Assert.Contains("2,100 HP", html);
        Assert.Contains("Final Eye", html);
        Assert.Contains("1,850 HP", html);

        Assert.DoesNotContain("<table", html);
        Assert.DoesNotContain("Handgun <Ammo>", html);
        Assert.DoesNotContain("M37 <Shotgun>", html);
    }

    [Fact]
    public void RenderHtml_IsDeterministicRegardlessOfRecordingOrder() {
        var first = new WalkthroughService();
        first.RecordStartingInventory(MainCampaignCharacter.Mia, [("Knife", "Survival Knife", 1)]);
        first.RecordStartingInventory(MainCampaignCharacter.Ethan, [("Handgun_M19", "M19 Handgun", 1)]);
        first.RecordWeaponPlacement("scene_b.scn.20", new Guid("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), 4, "Magnum", "44 MAG", "Extra item", "", 0, 0, 0);
        first.RecordWeaponPlacement("scene_a.scn.20", new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), 1, "Handgun_G17", "G17 Handgun", "Item replacement", "", 0, 0, 0);
        first.RecordWeaponStatRoll(WeaponID.Shotgun_M37, "M37 Shotgun", "Damage 1.2x", [new WalkthroughStatEntry("Damage", "1.2x")]);
        first.RecordWeaponStatRoll(WeaponID.Handgun_M19, "M19 Handgun", "Damage 0.9x", [new WalkthroughStatEntry("Damage", "0.9x")]);
        first.RecordBossHealth("JackMutated", "Jack Baker (Mutated)", "Eye 1", 1600, 1900f);
        first.RecordBossHealth("MiaChainsaw", "Mia Winters (Chainsaw)", "Health", 2300, 2600f);

        var second = new WalkthroughService();
        second.RecordStartingInventory(MainCampaignCharacter.Ethan, [("Handgun_M19", "M19 Handgun", 1)]);
        second.RecordStartingInventory(MainCampaignCharacter.Mia, [("Knife", "Survival Knife", 1)]);
        second.RecordWeaponPlacement("scene_a.scn.20", new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), 1, "Handgun_G17", "G17 Handgun", "Item replacement", "", 0, 0, 0);
        second.RecordWeaponPlacement("scene_b.scn.20", new Guid("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), 4, "Magnum", "44 MAG", "Extra item", "", 0, 0, 0);
        second.RecordWeaponStatRoll(WeaponID.Handgun_M19, "M19 Handgun", "Damage 0.9x", [new WalkthroughStatEntry("Damage", "0.9x")]);
        second.RecordWeaponStatRoll(WeaponID.Shotgun_M37, "M37 Shotgun", "Damage 1.2x", [new WalkthroughStatEntry("Damage", "1.2x")]);
        second.RecordBossHealth("MiaChainsaw", "Mia Winters (Chainsaw)", "Health", 2300, 2600f);
        second.RecordBossHealth("JackMutated", "Jack Baker (Mutated)", "Eye 1", 1600, 1900f);

        Assert.Equal(first.RenderHtml(12345), second.RenderHtml(12345));
    }
}
