using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Scenes;

internal sealed class GeneratorSceneEnvironment(Re7RandomizerGenerator randomizer) : ISceneEnvironment {
    public RszTypeRepository TypeRepository => randomizer.TypeRepository;
    public bool Exists(string path) => randomizer.HasRawFile(path);
    public bool HasModifiedFile(string path) => randomizer.HasWrittenFile(path);
    public ScnFile GetScene(string path) => randomizer.GetRawScnFile(path);
    public void SetFile(string path, ReadOnlyMemory<byte> data) =>
        randomizer.SetRawFile(path, SharedVanillaFiles.WholeArrayOf(data) ?? data.ToArray());
}
