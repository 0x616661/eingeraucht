using Eingeraucht.Cli;
using Eingeraucht.Core.Data;
using Microsoft.Extensions.Configuration;

const string Usage = """
    Eingeraucht – Verwaltungswerkzeug

    Nutzung:
      eingeraucht [--db <pfad>] user add <name>          Nutzer anlegen (Passwort wird abgefragt)
      eingeraucht [--db <pfad>] user passwd <name>       Passwort ändern (meldet alle Sitzungen ab)
      eingeraucht [--db <pfad>] user list                Nutzer auflisten
      eingeraucht [--db <pfad>] user delete <name> [-y]  Nutzer inkl. Pins löschen
      eingeraucht [--db <pfad>] germany import <datei>   Gemeinden aus DE_VG250.gpkg oder *.seed.json.gz importieren
      eingeraucht [--db <pfad>] europe import <datei>    Orte aus *.seed.json.gz importieren
      eingeraucht [--db <pfad>] locations stats          Anzahl Orte je Art und Land
      eingeraucht germany export-seed <DE_VG250.gpkg> <ziel.seed.json.gz>
      eingeraucht europe export-seed <cities500.zip> <admin1CodesASCII.txt> <ziel.seed.json.gz>
      eingeraucht health [url]                           Healthcheck der Web-App (für Container)

    Passwort nicht-interaktiv: echo "geheim123" | eingeraucht user add <name>
    Datenbank: --db, sonst ConnectionStrings__Default, sonst data/eingeraucht.db
    """;

var argList = args.ToList();
string? dbPath = null;
var dbIndex = argList.IndexOf("--db");
if (dbIndex >= 0)
{
    if (dbIndex + 1 >= argList.Count) return Fail("--db erwartet einen Pfad.");
    dbPath = argList[dbIndex + 1];
    argList.RemoveRange(dbIndex, 2);
}

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();
var connectionString = dbPath is not null
    ? $"Data Source={dbPath}"
    : config.GetConnectionString("Default") ?? "Data Source=data/eingeraucht.db";

string Arg(int i) => i < argList.Count ? argList[i] : "";

try
{
    if ((Arg(0), Arg(1)) == ("germany", "export-seed") && argList.Count == 4)
        return await LocationCommands.ExportGermanyAsync(argList[2], argList[3]);
    if ((Arg(0), Arg(1)) == ("europe", "export-seed") && argList.Count == 5)
        return await LocationCommands.ExportEuropeAsync(argList[2], argList[3], argList[4]);
    if (Arg(0) == "health")
        return await HealthCheck.RunAsync(Arg(1) is { Length: > 0 } url ? url : "http://localhost:8080/healthz");

    var known = (Arg(0), Arg(1)) is ("user", "add" or "passwd" or "list" or "delete") or ("germany" or "europe", "import") or ("locations", "stats");
    if (!known) return Fail(Usage);

    await using var db = new EingerauchtDbContext(DatabaseInitializer.CreateOptions(connectionString));
    await DatabaseInitializer.MigrateAsync(db);

    return (Arg(0), Arg(1)) switch
    {
        ("user", "add") when argList.Count == 3 => await UserCommands.AddAsync(db, argList[2]),
        ("user", "passwd") when argList.Count == 3 => await UserCommands.ChangePasswordAsync(db, argList[2]),
        ("user", "list") => await UserCommands.ListAsync(db),
        ("user", "delete") when argList.Count >= 3 => await UserCommands.DeleteAsync(db, argList[2], argList.Contains("-y") || argList.Contains("--yes")),
        ("germany", "import") when argList.Count == 3 => await LocationCommands.ImportGermanyAsync(db, argList[2]),
        ("europe", "import") when argList.Count == 3 => await LocationCommands.ImportEuropeAsync(db, argList[2]),
        ("locations", "stats") => await LocationCommands.StatsAsync(db),
        _ => Fail(Usage),
    };
}
catch (Exception ex) when (ex is IOException or InvalidDataException or Microsoft.Data.Sqlite.SqliteException)
{
    return Fail(ex.Message);
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}
