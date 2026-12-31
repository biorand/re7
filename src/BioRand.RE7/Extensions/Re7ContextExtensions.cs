using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Extensions;

internal static class Re7ContextExtensions {
    internal const string EnableSpecialConfigKey = "enable-special";

    extension(IReeRandomizerContext context) {
        private Re7RandomizerGenerator Generator => context as Re7RandomizerGenerator
            ?? throw new InvalidOperationException("The RE7 randomizer needs a Re7RandomizerGenerator context.");

        public RandomizerInput Input => context.Generator.Input;
        public int Seed => context.Generator.Input.Seed;
        public string User => context.GetConfigOption<string>("username") ?? "player";
        public List<string> UserTags => context.GetConfigOption<string>("tags")?.Split(",").ToList() ?? [];
        public bool IsDebugger => context.UserTags.Contains(Re7Randomizer.DebuggerTag);
        public DebugRecipeTable DebugRecipes => context.Generator.DebugRecipes;
        public (bool Download, bool DownloadDebuggerData) SheetSource => context.Generator.SheetSource;

        public bool HasSpecialTouch(string kind) {
            if (!context.GetConfigOption(EnableSpecialConfigKey, true))
                return false;

            var special = context.GetConfigOption<string>("special");
            return special?.Split(',').Contains(kind) == true;
        }

        public void AddLogFile(string name, string content) => context.Generator.AddLogFile(name, content);

        public void AddOutputAsset(RandomizerOutputAsset asset) => context.Generator.AddOutputAsset(asset);

        public RcolFile GetRcolFile(string path) {
            var data = context.TryGetFile(path);
            if (data == null || data.Length < 4)
                throw new RandomizerUserException($"Unable to read RCOL file '{path}'.");

            return new RcolFile(FileVersions.RcolFileVersion, data);
        }

        public void SetRcolFile(string path, RcolFile rcol) {
            context.SetFile(path, rcol.Data.ToArray());
        }

        public void ModifyRcolFile(string path, Action<RcolFile.Builder> callback) {
            var rcolFile = context.GetRcolFile(path);
            var builder = rcolFile.ToBuilder(context.TypeRepository);
            callback(builder);
            context.SetRcolFile(path, builder.Build());
        }
    }
}
