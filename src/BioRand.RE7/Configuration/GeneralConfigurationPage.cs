using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Configuration;

internal static class GeneralConfigurationPage {
    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var page = configDefinition.CreatePage("General");
        var group = page.CreateGroup("Game Progression");
        group.Items.Add(new GroupItem(){
            Id = ChapterJumpDataModifier.StartChapterConfigKey,
            Label = "Start Chapter",
            Description =
                "Choose where a new game starts.",
            Type = "dropdown",
            Options = [.. ChapterJumpDataModifier.StartChapterOptions.Select(option => option.Name)],
            Default = ChapterJumpDataModifier.NormalStartChapter
        });

        group.Items.Add(new GroupItem(){
            Id = BasementChainsawModifier.ConfigKey,
            Label = "Keep Chainsaw After Jack 2",
            Description = "Keep the chainsaw after cutting open the basement exit. Disable to discard it as in the original game.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Presentation");

        group.Items.Add(new GroupItem(){
            Id = MessageModifier.ConfigKey,
            Label = "Randomize Flavor Text",
            Description = "Replace selected UI messages with BioRand jokes and alternate text.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = SubtitleModifier.ConfigKey,
            Label = "Shuffle Dialog Subtitles",
            Description = "Shuffle dialog subtitle lines within each language. UI, menu, and item text are untouched.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = BiorandTitleModifier.ConfigKey,
            Label = "Use BioRand Main Menu Theme",
            Description =
                "Show the BioRand logo and customized New Game text on the main menu.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Quality of Life");

        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.PauseInventoryConfigKey,
            Label = "Pause While Inventory Is Open",
            Description =
                "Pause gameplay while browsing the inventory and crafting tabs. Requires REFramework.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.DisableMiaOpeningDamageConfigKey,
            Label = "Disable Opening Mia Scripted Damage",
            Description =
                "Prevent health loss during Mia's first scripted knife encounter, including the stair throw and finishing struggle. Later Mia fights retain normal damage. Requires REFramework.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = MadhouseSaveModifier.ConfigKey,
            Label = "Use Normal Saving on Madhouse",
            Description =
                "Use the Easy/Normal autosave and manual save behavior on Madhouse, without requiring cassette tapes.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = InventoryManagementModifier.ConfigKey,
            Label = "Flexible Inventory Management",
            Description =
                "Allow Birthday blasters to be moved to item boxes, and allow non-key items and found footage tapes to be discarded.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = SkipIntroMoviesModifier.ConfigKey,
            Label = "Skip Intro Movies",
            Description =
                "Skip the health warning, the publisher logos, the RE Engine logo movie and the title movie when the game starts.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.SkipTitlePromptConfigKey,
            Label = "Skip Press Any Key Screen",
            Description =
                "Open the main menu as soon as the game has started, without the press any key screen. Requires REFramework.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = SkipCarDriveIntroModifier.ConfigKey,
            Label = "Skip Car-Drive Intro",
            Description =
                "Skip the driving movie at the start of a new game, and begin at the car outside the Baker estate.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.SkipCutscenesConfigKey,
            Label = "Skip Cutscenes",
            Description =
                "Skip story cutscenes and story movies as soon as they start. Each cutscene still reaches its own end, so progression is unchanged. Requires REFramework.",
            Type = "switch",
            Default = false
        });

        group = page.CreateGroup("Content Pools");

        group.Items.Add(new GroupItem(){
            Id = DlcContent.BaseGameOnlyConfigKey,
            Label = "Base Game Only (No DLC Required)",
            Description = "Generate for an installation without DLC. Excludes DLC items, weapons, Birthday skills, purchased coins, and imported Nightmare Jack variants, including authored extra placements. Overrides conflicting content options. Disable to use the DLC catalog on an installation with all DLC installed.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = ItemRandomizer.AllowBonusItemsConfigKey,
            Label = "Allow Unlockable Items",
            Description =
                "Include unlockable rewards such as the Albert-01R, Infinite Ammo, and defense scrolls in randomized item pools.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = ItemRandomizer.AllowDlcItemsConfigKey,
            Label = "Allow DLC Items",
            Description = "Include supported DLC items and weapons in randomized item pools. Ignored while Base Game Only is enabled.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = DlcCampaignWeapons.ConfigKey,
            Label = "Experimental DLC Campaign Weapons",
            Description = "Include Tactical Knife, Samurai Edge, Thor's Hammer, Joe's M21, Spirit Blade, all three AMG gauntlets, Not a Hero grenades, and End of Zoe throwing knives, spears and Stake Bombs in the campaign. " +
                "Requires Base Game Only disabled, Allow DLC Items, and a baseline built by setup from an installation with Not a Hero and End of Zoe. Save/load and player transitions remain experimental.",
            Type = "switch",
            Default = false
        });
    }
}
