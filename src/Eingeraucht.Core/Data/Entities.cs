namespace Eingeraucht.Core.Data;

public class User
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string PasswordHash { get; set; }

    /// <summary>Changes on password change; invalidates existing login cookies.</summary>
    public required string SecurityStamp { get; set; }

    public DateTime CreatedAt { get; set; }
    public List<SmokedCity> SmokedCities { get; set; } = [];
}

public enum LocationKind
{
    /// <summary>German municipality with town rights ("Stadt"), BKG VG250.</summary>
    City,

    /// <summary>German municipality without town rights, BKG VG250.</summary>
    Municipality,

    /// <summary>Populated place elsewhere in Europe, GeoNames (point only).</summary>
    Place,
}

/// <summary>Something a pin can belong to: a German municipality (with boundary) or a European place (point).</summary>
public class Location
{
    public int Id { get; set; }

    /// <summary>Source-specific unique key: "DE:{AGS}" or "GN:{GeoNames id}".</summary>
    public required string Key { get; set; }

    public required string Name { get; set; }

    /// <summary>Official designation, e.g. "Stadt", "Gemeinde", "Markt"; "Ort" for GeoNames places.</summary>
    public required string Bez { get; set; }

    public LocationKind Kind { get; set; }

    /// <summary>ISO 3166-1 alpha-2.</summary>
    public required string CountryCode { get; set; }

    /// <summary>Bundesland in Germany, first-level administrative division elsewhere.</summary>
    public required string Region { get; set; }

    /// <summary>Point inside the municipality, or the place's position.</summary>
    public double CenterLat { get; set; }
    public double CenterLon { get; set; }

    /// <summary>Boundary as WKB in WGS84 (x = lon, y = lat); only for German municipalities.</summary>
    public byte[]? Geometry { get; set; }

    public int? Population { get; set; }

    /// <summary>False when a newer import no longer contains the location but pins still reference it.</summary>
    public bool Active { get; set; } = true;
}

public class SmokedCity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int LocationId { get; set; }
    public Location Location { get; set; } = null!;
    public DateOnly SmokedOn { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Reported position (WGS84); the pin is placed exactly here.</summary>
    public double Lat { get; set; }
    public double Lon { get; set; }

    public PinSource Source { get; set; }

    /// <summary>What was done here; each activity has its own map, list and progress.</summary>
    public PinActivity Activity { get; set; }

    /// <summary>Other users the owner smoked with; the pin shows up for them too.</summary>
    public List<PinParticipant> Participants { get; set; } = [];
}

/// <summary>A user added to someone else's pin. Only the owner adds; the participant may leave.</summary>
public class PinParticipant
{
    public int SmokedCityId { get; set; }
    public SmokedCity SmokedCity { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime AddedAt { get; set; }
}

public enum PinSource
{
    /// <summary>Position from the device's geolocation.</summary>
    Gps,

    /// <summary>Coordinates entered by hand.</summary>
    Manual,
}

public enum PinActivity
{
    /// <summary>"Hier einrauchen".</summary>
    Smoke,

    /// <summary>"Hier lecker Bierchen".</summary>
    Beer,
}

/// <summary>Cached OpenStreetMap data (prohibited-zone sources) for one slippy-map tile.</summary>
public class ZoneTile
{
    public int Z { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public DateTime FetchedAt { get; set; }

    /// <summary>Gzip-compressed JSON array of OSM elements.</summary>
    public required byte[] Data { get; set; }
}

public class AppMeta
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}
