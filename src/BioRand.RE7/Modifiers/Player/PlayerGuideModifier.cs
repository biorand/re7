using BioRand.RE7.Models;
using BioRand.RE7;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.PlayerGuide)]
internal sealed class PlayerGuideModifier(IReeRandomizerContext context) : Modifier {
    internal const string IconPath = "natives/stm/ui/ui0100/tex/ui0101_01_iam.tex.35";
    internal const string Title = "! BioRand Survival Guide";
    internal const string Description = "Read this before playing.\r\nImportant tips for progression,\r\ninventory space and saving.";
    internal static readonly string Guide = """
        Do not skip the deputy's window cutscene before
        the garage fight with Jack.

        Do not skip the morgue puzzle before the
        Scissor Jack boss fight.

        Visit the room beneath the Old House fireplace
        for the Mia/Lucas cutscene before progressing
        further through the Old House.
        <PAGE>Lucas no longer takes your items before the puzzle
        room. Leave enough inventory space for its items.

        By default, Madhouse checkpoints are enabled
        and saving does not require cassette tapes.

        Still stuck? Report your seed, room and objective,
        and keep the affected save for investigation.
        """.ReplaceLineEndings("\r\n");

    public override void Apply(RandomizerLogger logger) {
        context.ModifyMsgFile("message/ui_item_mes.msg".MessageFile(), messages => {
            messages.SetStringAll("Item_002", Title);
            messages.SetStringAll("Item_002_Desc", Description);
        });
        context.ModifyMsgFile("message/ui_file_mes.msg".MessageFile(), messages => {
            messages.SetStringAll("File_Title_063", Title);
            messages.SetStringAll("File_Title_063_Desc", Guide);
        });
        context.SetFile(IconPath, EmbeddedData.GetFile("player-guide-icon.tex.35"));
        logger.LogLine("Replaced Mia's email with the BioRand survival guide.");
    }
}
