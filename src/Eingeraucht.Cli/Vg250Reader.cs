using Eingeraucht.Core.Locations;
using Microsoft.Data.Sqlite;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.IO;
using NetTopologySuite.Operation.Union;
using NetTopologySuite.Simplify;
using ProjNet.CoordinateSystems;
using ProjNet.CoordinateSystems.Transformations;

namespace Eingeraucht.Cli;

/// <summary>
/// Reads all German municipalities from the BKG VG250 GeoPackage (layer vg250_gem, EPSG:25832)
/// and converts them into simplified WGS84 boundaries.
/// </summary>
internal static class Vg250Reader
{
    private const string Layer = "vg250_gem";
    private const int LandAreaGf = 4; // GF 4 = land areas (excludes water bodies)
    private const double SimplifyToleranceMeters = 20;
    private const double CoordinatePrecision = 1e5; // ~1 m

    // Forests, lakes etc. that belong to no municipality.
    private const string UnincorporatedBez = "Gemeindefreies Gebiet";

    private const string Etrs89Utm32N =
        "PROJCS[\"ETRS89 / UTM zone 32N\",GEOGCS[\"ETRS89\",DATUM[\"European_Terrestrial_Reference_System_1989\"," +
        "SPHEROID[\"GRS 1980\",6378137,298.257222101]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]]," +
        "PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"latitude_of_origin\",0],PARAMETER[\"central_meridian\",9]," +
        "PARAMETER[\"scale_factor\",0.9996],PARAMETER[\"false_easting\",500000],PARAMETER[\"false_northing\",0],UNIT[\"metre\",1]]";

    public static MunicipalitySeedFile ReadSeed(string gpkgPath, Action<string> log)
    {
        if (!File.Exists(gpkgPath)) throw new FileNotFoundException($"GeoPackage '{gpkgPath}' nicht gefunden.");

        using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = gpkgPath, Mode = SqliteOpenMode.ReadOnly }.ToString());
        conn.Open();

        var (table, geomColumn, lastChange) = FindLayer(conn);
        var reader = new GeoPackageGeoReader();
        var parts = new Dictionary<string, (string Name, string Bez, List<Geometry> Geometries)>();
        var bezCounts = new SortedDictionary<string, (int Cities, int Others)>();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = $"SELECT * FROM \"{table}\"";
            using var rows = cmd.ExecuteReader();
            int Col(string name) => Enumerable.Range(0, rows.FieldCount)
                .First(i => rows.GetName(i).Equals(name, StringComparison.OrdinalIgnoreCase));
            int gf = Col("gf"), ags = Col("ags"), gen = Col("gen"), bez = Col("bez"), geom = Col(geomColumn);

            while (rows.Read())
            {
                if (Convert.ToInt32(rows.GetValue(gf)) != LandAreaGf) continue;

                var agsValue = rows.GetString(ags);
                var bezValue = rows.IsDBNull(bez) ? "" : rows.GetString(bez);
                if (bezValue == UnincorporatedBez) continue;

                var counts = bezCounts.GetValueOrDefault(bezValue);
                bezCounts[bezValue] = LocationImporter.IsCity(agsValue, bezValue) ? (counts.Cities + 1, counts.Others) : (counts.Cities, counts.Others + 1);

                if (!parts.TryGetValue(agsValue, out var entry))
                    parts[agsValue] = entry = (rows.GetString(gen), bezValue, []);
                entry.Geometries.Add(reader.Read((byte[])rows.GetValue(geom)));
            }
        }

        log("Bezeichnungen in VG250 (GF=4): Städte / Gemeinden");
        foreach (var (bezValue, (cityCount, otherCount)) in bezCounts)
            log($"  {cityCount,5} / {otherCount,5}  {bezValue}");

        var transform = CreateTransform();
        var writer = new WKTWriter();
        var municipalities = new List<MunicipalitySeedRecord>(parts.Count);
        foreach (var (agsValue, (name, bezValue, geometries)) in parts.OrderBy(p => p.Key))
        {
            var area = geometries.Count == 1 ? geometries[0] : UnaryUnionOp.Union(geometries);
            area = TopologyPreservingSimplifier.Simplify(area, SimplifyToleranceMeters);

            var center = area.Centroid;
            if (!area.Covers(center)) center = area.InteriorPoint;

            var wgs = ToWgs84(area, transform);
            if (!wgs.IsValid) wgs = GeometryFixer.Fix(wgs);
            var (lon, lat) = Project(transform, center.X, center.Y);

            municipalities.Add(new MunicipalitySeedRecord(agsValue, name, bezValue, Math.Round(lat, 6), Math.Round(lon, 6), writer.Write(wgs)));
        }

        log($"{municipalities.Count} Gemeinden gelesen, davon {municipalities.Count(m => LocationImporter.IsCity(m.Ags, m.Bez))} Städte.");

        var version = "vg250-" + (DateTime.TryParse(lastChange, out var d) ? d.ToString("yyyy-MM-dd") : "unbekannt");
        return new MunicipalitySeedFile(version, "© GeoBasis-DE / BKG (VG250), dl-de/by-2-0", municipalities);
    }

    private static (string Table, string GeomColumn, string? LastChange) FindLayer(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT g.table_name, g.column_name, c.last_change
            FROM gpkg_geometry_columns g LEFT JOIN gpkg_contents c ON c.table_name = g.table_name
            WHERE lower(g.table_name) = $layer
            """;
        cmd.Parameters.AddWithValue("$layer", Layer);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new InvalidDataException($"Ebene '{Layer}' nicht im GeoPackage gefunden.");
        return (r.GetString(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2));
    }

    private static MathTransform CreateTransform()
    {
        var utm = (ProjectedCoordinateSystem)new CoordinateSystemFactory().CreateFromWkt(Etrs89Utm32N);
        return new CoordinateTransformationFactory().CreateFromCoordinateSystems(utm, utm.GeographicCoordinateSystem).MathTransform;
    }

    private static (double Lon, double Lat) Project(MathTransform transform, double x, double y)
    {
        var p = transform.Transform([x, y]);
        return (p[0], p[1]);
    }

    private static Geometry ToWgs84(Geometry geometry, MathTransform transform)
    {
        var copy = geometry.Copy();
        copy.Apply(new TransformFilter(transform));
        copy.SRID = 4326;
        return copy;
    }

    private sealed class TransformFilter(MathTransform transform) : ICoordinateSequenceFilter
    {
        public bool Done => false;
        public bool GeometryChanged => true;

        public void Filter(CoordinateSequence seq, int i)
        {
            var (lon, lat) = Project(transform, seq.GetX(i), seq.GetY(i));
            seq.SetX(i, Math.Round(lon * CoordinatePrecision) / CoordinatePrecision);
            seq.SetY(i, Math.Round(lat * CoordinatePrecision) / CoordinatePrecision);
        }
    }
}
