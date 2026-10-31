namespace Eingeraucht.Api.Zones;

public readonly record struct BoundingBox(double South, double West, double North, double East)
{
    public bool Intersects(BoundingBox o) => South <= o.North && North >= o.South && West <= o.East && East >= o.West;

    public static BoundingBox Union(IEnumerable<BoundingBox> boxes) => boxes.Aggregate((a, b) =>
        new BoundingBox(Math.Min(a.South, b.South), Math.Min(a.West, b.West), Math.Max(a.North, b.North), Math.Max(a.East, b.East)));
}

/// <summary>Slippy-map tile (Web Mercator, same scheme as the OSM tiles).</summary>
public readonly record struct Tile(int Z, int X, int Y)
{
    public BoundingBox Bounds
    {
        get
        {
            var n = 1 << Z;
            return new BoundingBox(LatOf(Y + 1, n), X * 360.0 / n - 180, LatOf(Y, n), (X + 1) * 360.0 / n - 180);
        }
    }

    private static double LatOf(int y, int n) => Math.Atan(Math.Sinh(Math.PI * (1 - 2.0 * y / n))) * 180 / Math.PI;

    public static Tile At(int z, double lat, double lon)
    {
        var n = 1 << z;
        var latRad = Math.Clamp(lat, -85.05, 85.05) * Math.PI / 180;
        var x = (int)Math.Floor((lon + 180) / 360 * n);
        var y = (int)Math.Floor((1 - Math.Log(Math.Tan(latRad) + 1 / Math.Cos(latRad)) / Math.PI) / 2 * n);
        return new Tile(z, Math.Clamp(x, 0, n - 1), Math.Clamp(y, 0, n - 1));
    }

    public static List<Tile> Covering(int z, BoundingBox box)
    {
        var nw = At(z, box.North, box.West);
        var se = At(z, box.South, box.East);
        var tiles = new List<Tile>();
        for (var x = nw.X; x <= se.X; x++)
            for (var y = nw.Y; y <= se.Y; y++)
                tiles.Add(new Tile(z, x, y));
        return tiles;
    }
}
