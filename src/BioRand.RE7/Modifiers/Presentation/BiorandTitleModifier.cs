using BioRand.RE7;
using BioRand.RE7.Models;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Messages;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.BiorandTitle)]
internal class BiorandTitleModifier(IReeRandomizerContext context) : Modifier {
    internal const string ConfigKey = "main-menu-biorand-touch";

    private readonly Guid NewGameTextGuid = new("07d3faa6-af33-4452-b570-d607c1bc1d9c");

    private bool Enabled => context.GetConfigOption<bool>(ConfigKey);

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"BioRand title: {Enabled}");

    public override void Apply(RandomizerLogger logger) {
        if (!Enabled)
            return;

        context.ApplyOverlay(context.GetSupplementFile("biorand_title.zip")!);

        var languagesWithEnglishText = new List<LanguageId>(){
            LanguageId.English,
            LanguageId.Japanese,
            LanguageId.Russian,
            LanguageId.Polish,
            LanguageId.Korean,
            LanguageId.Arabic,
            LanguageId.TransitionalChinese,
            LanguageId.SimplelifiedChinese,
            LanguageId.Thai
        };

        context.ModifyMsgFile("message/ui_menu_mes.msg".MessageFile(), message => {
            languagesWithEnglishText.ForEach(lang => {
                message.SetString(NewGameTextGuid, lang, "NEW BIORAND7 GAME");
            });

            message.SetString(NewGameTextGuid, LanguageId.German, "NEUES BIORAND7 SPIEL");
            message.SetString(NewGameTextGuid, LanguageId.Spanish, "NUEVA BIORAND7 PARTIDA");
            message.SetString(NewGameTextGuid, LanguageId.PortugueseBr, "NOVO BIORAND7 JOGO");
        });
    }
}