using System.Text;
using System.Text.RegularExpressions;

namespace BioRand.RE7.Tests;

public class RepoHygieneTests {
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase){
        ".cs", ".md", ".lua", ".ps1", ".py", ".sh", ".json", ".yml", ".yaml",
        ".props", ".csproj", ".sln", ".editorconfig",
    };

    internal static string FindRepoRoot() {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "biorand-re7.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static IEnumerable<string> EnumerateCodeFiles() {
        var root = FindRepoRoot();
        var dataRoot = Path.Combine(root, "src", "BioRand.RE7", "data") + Path.DirectorySeparatorChar;
        var luaRoot = Path.Combine(dataRoot, "reframework") + Path.DirectorySeparatorChar;

        var files = Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly)
            .Concat(new[] { "src", "test", ".github" }
                .Select(x => Path.Combine(root, x))
                .Where(Directory.Exists)
                .SelectMany(x => Directory.EnumerateFiles(x, "*", SearchOption.AllDirectories)));

        foreach (var file in files) {
            var parts = Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (parts.Any(p => p is "bin" or "obj" or "TestResults"))
                continue;
            if (parts is ["src", "reeutils", ..])
                continue;
            if (file.StartsWith(dataRoot, StringComparison.Ordinal) && !file.StartsWith(luaRoot, StringComparison.Ordinal))
                continue;
            if (TextExtensions.Contains(Path.GetExtension(file)))
                yield return file;
        }
    }

    [Fact]
    public void CodeFiles_ContainNoEmDash() {
        var root = FindRepoRoot();
        var files = EnumerateCodeFiles().ToArray();
        Assert.True(files.Length > 100, $"Expected the scan to cover the source tree, got {files.Length} files");

        var violations = files
            .Where(file => File.ReadAllText(file, Encoding.UTF8).Contains('\u2014'))
            .Select(file => Path.GetRelativePath(root, file))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void TestFiles_ContainNoSkippedTests() {
        var testDir = Path.Combine(FindRepoRoot(), "test", "BioRand.RE7.Tests");
        var violations = new List<string>();
        foreach (var file in Directory.EnumerateFiles(testDir, "*.cs", SearchOption.AllDirectories)) {
            var rel = Path.GetRelativePath(testDir, file).Replace('\\', '/');
            if (rel.StartsWith("obj/", StringComparison.Ordinal) || rel.StartsWith("bin/", StringComparison.Ordinal) ||
                rel == "RepoHygieneTests.cs")
                continue;
            var code = File.ReadAllText(file, Encoding.UTF8);
            if (Regex.IsMatch(code, @"\[(Fact|Theory)\s*\([^\]]*\bSkip\s*="))
                violations.Add($"{rel}: contains skipped test attribute");
            if (Regex.IsMatch(code, @"(?m)^\s*Skip\s*="))
                violations.Add($"{rel}: sets Skip from a custom test attribute");
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Build_TreatsWarningsAsErrors() {
        var props = File.ReadAllText(Path.Combine(FindRepoRoot(), "Directory.Build.props"));
        Assert.Contains("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>", props, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedLua_StaysUnderTheLocalVariableLimit() {
        var root = FindRepoRoot();
        var luaDir = Path.Combine(root, "src", "BioRand.RE7", "data", "reframework", "autorun");
        var files = Directory.EnumerateFiles(luaDir, "*.lua", SearchOption.AllDirectories).ToArray();
        Assert.NotEmpty(files);

        foreach (var file in files) {
            var topLevelLocals = CountTopLevelLuaLocals(File.ReadAllText(file, Encoding.UTF8));
            Assert.True(topLevelLocals < 180,
                $"{Path.GetRelativePath(root, file)}: top-level local count {topLevelLocals} approaches Lua's 200-local limit.");
        }
    }

    private static int CountTopLevelLuaLocals(string lua) {
        var count = 0;
        foreach (var rawLine in lua.Split('\n')) {
            var line = rawLine.TrimEnd('\r');
            if (!line.StartsWith("local ", StringComparison.Ordinal) && !line.StartsWith("local\t", StringComparison.Ordinal))
                continue;
            var rest = line["local".Length..].TrimStart();
            if (rest.StartsWith("function", StringComparison.Ordinal) &&
                (rest.Length == "function".Length || !char.IsLetterOrDigit(rest["function".Length]))) {
                count++;
                continue;
            }

            var eqIdx = rest.IndexOf('=');
            var lhs = eqIdx >= 0 ? rest[..eqIdx] : rest;
            count += 1 + lhs.Count(c => c == ',');
        }

        return count;
    }
}
