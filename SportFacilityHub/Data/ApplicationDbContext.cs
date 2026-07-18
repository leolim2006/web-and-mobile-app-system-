using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Models;

namespace SportFacilityHub.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<AppUser> Users { get; set; }
        public DbSet<Facility> Facilities { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<MaintenanceLog> MaintenanceLogs { get; set; }
        public DbSet<UsageLog> UsageLogs { get; set; }
        public DbSet<Admin> Admins { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Admin>()
                .HasIndex(a => a.Username)
                .IsUnique();

            // A student ID is not enforced unique at the SQL level in the
            // original python app either (uniqueness is checked in the
            // service layer before insert) - kept the same way here so the
            // friendlier service-level error message is what the user sees.
            modelBuilder.Entity<AppUser>()
                .HasIndex(u => u.StudentId);

            modelBuilder.Entity<Booking>()
                .HasOne(b => b.Facility)
                .WithMany(f => f.Bookings)
                .HasForeignKey(b => b.FacilityId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Booking>()
                .HasOne(b => b.User)
                .WithMany(u => u.Bookings)
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MaintenanceLog>()
                .HasOne(m => m.Facility)
                .WithMany(f => f.MaintenanceLogs)
                .HasForeignKey(m => m.FacilityId)
                .OnDelete(DeleteBehavior.Cascade);

            // Restrict (not Cascade) here: a Facility delete would otherwise
            // reach UsageLogs via two different paths (directly, and via
            // Bookings -> UsageLogs), which SQL Server refuses to set up as
            // multiple cascade paths. Deleting a facility with usage logs is
            // blocked instead of silently cascading, which is safer anyway.
            modelBuilder.Entity<UsageLog>()
                .HasOne(u => u.Facility)
                .WithMany(f => f.UsageLogs)
                .HasForeignKey(u => u.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UsageLog>()
                .HasOne(u => u.Booking)
                .WithMany()
                .HasForeignKey(u => u.BookingId)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
