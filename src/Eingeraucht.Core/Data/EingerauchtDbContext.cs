using Microsoft.EntityFrameworkCore;

namespace Eingeraucht.Core.Data;

public class EingerauchtDbContext(DbContextOptions<EingerauchtDbContext> options) : DbContext(options)
{
    public const int NoteMaxLength = 500;

    public DbSet<User> Users => Set<User>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<SmokedCity> SmokedCities => Set<SmokedCity>();
    public DbSet<PinParticipant> PinParticipants => Set<PinParticipant>();
    public DbSet<AppMeta> Meta => Set<AppMeta>();
    public DbSet<ZoneTile> ZoneTiles => Set<ZoneTile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(u => u.Username).HasMaxLength(64).UseCollation("NOCASE");
            e.HasIndex(u => u.Username).IsUnique();
        });

        b.Entity<Location>(e =>
        {
            e.Property(l => l.Key).HasMaxLength(32);
            e.HasIndex(l => l.Key).IsUnique();
            e.Property(l => l.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(l => l.CountryCode).HasMaxLength(2);
        });

        b.Entity<SmokedCity>(e =>
        {
            e.Property(s => s.Note).HasMaxLength(NoteMaxLength);
            e.Property(s => s.Source).HasConversion<string>().HasMaxLength(16);
            e.Property(s => s.Activity).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(s => new { s.UserId, s.LocationId });
            e.HasOne(s => s.User).WithMany(u => u.SmokedCities).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Location).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PinParticipant>(e =>
        {
            e.HasKey(p => new { p.SmokedCityId, p.UserId });
            e.HasOne(p => p.SmokedCity).WithMany(s => s.Participants).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AppMeta>().HasKey(m => m.Key);
        b.Entity<ZoneTile>().HasKey(t => new { t.Z, t.X, t.Y });
    }
}
