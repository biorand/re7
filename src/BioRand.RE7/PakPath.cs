using IntelOrca.Biohazard.REE.Cryptography;

namespace BioRand.RE7;

public static class PakPath {
    private const string Prefix = "natives/stm/";

    extension(string path) {
        public string Of()
            => $"{Prefix}{path}".ToLowerInvariant();

        public string UserFile()
            => $"{path.Of()}.{FileVersions.UserFileVersion}".ToLowerInvariant();

        public string SceneFile()
            => $"{path.Of()}.{FileVersions.SceneFileVersion}".ToLowerInvariant();

        public string MessageFile()
            => $"{path.Of()}.{FileVersions.MsgFileVersion}".ToLowerInvariant();

        public string RcolFile()
            => $"{path.Of()}.{FileVersions.RcolFileVersion}".ToLowerInvariant();

        public ulong PakHash() {
            var normalized = path.Replace('\\', '/');
            var lower = (uint)MurMur3.HashData(normalized.ToLowerInvariant());
            var upper = (uint)MurMur3.HashData(normalized.ToUpperInvariant());
            return ((ulong)upper << 32) | lower;
        }

        public string FromAbsolutePath()
            =>
                path.Without(path.SubstringBefore(Prefix)).Of().ToLowerInvariant();
    }
}