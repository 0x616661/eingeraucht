namespace Eingeraucht.Tests;

internal static class TestPaths
{
    public static string RepoRoot { get; } = FindRepoRoot();

    public static string GermanySeed => Path.Combine(RepoRoot, "data", "de-gemeinden.seed.json.gz");
    public static string EuropeSeed => Path.Combine(RepoRoot, "data", "europe-orte.seed.json.gz");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Eingeraucht.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
