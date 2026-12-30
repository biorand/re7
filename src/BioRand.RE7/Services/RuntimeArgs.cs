using System.Text;

namespace BioRand.RE7.Services;

internal static class RuntimeArgs {
    internal const string Path = "natives/stm/runtime.args";

    internal static byte[] LargerHeaps => Build("/DefaultMemorySize:1073741824", "/ResourceMemorySize:1610612736");

    internal static byte[] Build(params string[] switches)
        => Encoding.Unicode.GetBytes(string.Concat(switches.Select(x => x + "\n")));
}
