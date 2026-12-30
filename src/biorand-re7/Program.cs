using System.Text;

namespace BioRand.RE7;

internal class Program {
    public static int Main(string[] args) {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;
        return CreateApp().Run(args);
    }

    internal static Re7RandomizerApp CreateApp() => new() { RandomSeedSource = () => Random.Shared.Next() };
}
