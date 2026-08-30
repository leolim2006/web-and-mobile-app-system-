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
        public DbSet<OtpCode> OtpCodes { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Feedback> Feedbacks { get; set; }
        public DbSet<FeedbackImage> FeedbackImages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Admin>()
                .HasIndex(a => a.Username)
                .IsUnique();

            // MemberId (M-0001 etc.) isn't enforced unique at the SQL level,
            // matching how the rest of the app checks uniqueness in the
            // service layer for a friendlier error message - but Username
            // (the actual login credential) IS a hard unique constraint,
            // since two people picking the same login name is a real
            // collision, not just an admin data-entry mistake to flag.
            modelBuilder.Entity<AppUser>()
                .HasIndex(u => u.MemberId);
            modelBuilder.Entity<AppUser>()
                .HasIndex(u => u.Username)
                .IsUnique();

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

            modelBuilder.Entity<OtpCode>()
                .HasOne(o => o.User)
                .WithMany(u => u.OtpCodes)
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Payment>()
                .HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Payment>()
                .HasIndex(p => p.TransactionRef);

            // Feedback can come from an anonymous visitor (no account), so
            // the FK to AppUser must NOT cascade-delete the feedback itself
            // if that user is later removed - Restrict keeps the feedback
            // history intact either way.
            modelBuilder.Entity<Feedback>()
                .HasOne(f => f.SubmittedByUser)
                .WithMany()
                .HasForeignKey(f => f.SubmittedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<FeedbackImage>()
                .HasOne(i => i.Feedback)
                .WithMany(f => f.Images)
                .HasForeignKey(i => i.FeedbackId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
