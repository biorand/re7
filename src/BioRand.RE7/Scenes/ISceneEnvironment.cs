using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Scenes;

internal interface ISceneEnvironment {
    RszTypeRepository TypeRepository { get; }
    bool Exists(string path);
    bool HasModifiedFile(string path);
    ScnFile GetScene(string path);
    void SetFile(string path, ReadOnlyMemory<byte> data);
}
