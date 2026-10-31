namespace Eingeraucht.Api;

public class EingerauchtOptions
{
    public const string Section = "Eingeraucht";

    /// <summary>German municipalities seed (VG250), imported on startup when newer than the database.</summary>
    public string GermanySeedPath { get; set; } = "data/de-gemeinden.seed.json.gz";

    /// <summary>European places seed (GeoNames), imported on startup when newer than the database.</summary>
    public string EuropeSeedPath { get; set; } = "data/europe-orte.seed.json.gz";

    /// <summary>Where ASP.NET Data Protection keys are stored; must be persistent or logins break on restart.</summary>
    public string? DataProtectionKeysPath { get; set; }

    /// <summary>Always mark the auth cookie Secure. When false, it is Secure only on HTTPS requests.</summary>
    public bool CookieSecure { get; set; }

    /// <summary>Login attempts allowed per client IP and minute.</summary>
    public int LoginAttemptsPerMinute { get; set; } = 10;

    /// <summary>Overpass instances for the prohibited-zone data, tried in order; <see cref="DefaultOverpassUrls"/> when empty.</summary>
    /// <remarks>No initializer: the configuration binder appends to existing arrays instead of replacing them.</remarks>
    public string[] OverpassUrls { get; set; } = [];

    public static readonly string[] DefaultOverpassUrls =
    [
        "https://overpass-api.de/api/interpreter",
        "https://overpass.private.coffee/api/interpreter",
        "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
    ];

    /// <summary>How long cached zone tiles count as fresh (half a year); older ones are refreshed but still served if Overpass fails.</summary>
    public int ZoneCacheMonths { get; set; } = 6;
}
