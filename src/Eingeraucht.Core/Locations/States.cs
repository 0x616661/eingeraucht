namespace Eingeraucht.Core.Locations;

public static class States
{
    private static readonly Dictionary<string, string> ByAgsPrefix = new()
    {
        ["01"] = "Schleswig-Holstein",
        ["02"] = "Hamburg",
        ["03"] = "Niedersachsen",
        ["04"] = "Bremen",
        ["05"] = "Nordrhein-Westfalen",
        ["06"] = "Hessen",
        ["07"] = "Rheinland-Pfalz",
        ["08"] = "Baden-Württemberg",
        ["09"] = "Bayern",
        ["10"] = "Saarland",
        ["11"] = "Berlin",
        ["12"] = "Brandenburg",
        ["13"] = "Mecklenburg-Vorpommern",
        ["14"] = "Sachsen",
        ["15"] = "Sachsen-Anhalt",
        ["16"] = "Thüringen",
    };

    public static string FromAgs(string ags) =>
        ags.Length >= 2 && ByAgsPrefix.TryGetValue(ags[..2], out var state) ? state : "";
}
