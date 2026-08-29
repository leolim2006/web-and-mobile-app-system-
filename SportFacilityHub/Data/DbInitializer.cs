using SportFacilityHub.Models;
using SportFacilityHub.Services;

namespace SportFacilityHub.Data
{
    /// <summary>
    /// Seeds demo data on first run: a default admin account, three demo
    /// members/staff, and ten real gym facilities. Called once from
    /// Program.cs after migrations are applied.
    /// </summary>
    public static class DbInitializer
    {
        public static void Seed(ApplicationDbContext db)
        {
            if (!db.Admins.Any())
            {
                var salt = PasswordHasher.GenerateSalt();
                db.Admins.Add(new Admin
                {
                    AdminId = "A-0001",
                    Username = "admin",
                    Salt = salt,
                    PasswordHash = PasswordHasher.Hash("admin123", salt),
                    Role = "Admin",
                    ProfilePicturePath = "/uploads/admins/admin.png",
                    CreatedAt = DateTime.Now
                });
            }

            if (!db.Users.Any())
            {
                var salt1 = PasswordHasher.GenerateSalt();
                var salt2 = PasswordHasher.GenerateSalt();
                var salt3 = PasswordHasher.GenerateSalt();

                db.Users.AddRange(
                    new AppUser
                    {
                        Name = "Leo Tan", Role = "Member", Email = "leo@example.com",
                        Username = "leotan", MemberId = "M-0001",
                        ExpiryDate = DateTime.Today.AddYears(1), BarcodeNumber = "100001",
                        ProfilePicturePath = "/uploads/profiles/leo-tan.png",
                        Address = "12, Jalan Riang, 11200 Penang, Malaysia",
                        PhoneCountryCode = "+60", PhoneNumber = "123456789",
                        IsEmailVerified = true, PortalPasswordSalt = salt1,
                        PortalPasswordHash = PasswordHasher.Hash("member123", salt1)
                    },
                    new AppUser
                    {
                        Name = "Aisha Rahman", Role = "Member", Email = "aisha@example.com",
                        Username = "aisharahman", MemberId = "M-0002",
                        ExpiryDate = DateTime.Today.AddYears(1), BarcodeNumber = "100002",
                        ProfilePicturePath = "/uploads/profiles/dr-aisha-rahman.png",
                        Address = "45, Jalan Bahagia, 10450 Penang, Malaysia",
                        PhoneCountryCode = "+60", PhoneNumber = "134567890",
                        IsEmailVerified = true, PortalPasswordSalt = salt2,
                        PortalPasswordHash = PasswordHasher.Hash("member123", salt2)
                    },
                    new AppUser
                    {
                        Name = "Facilities Office", Role = "Staff", Email = "facilities@example.com",
                        Username = "facilitiesoffice", MemberId = "M-0003",
                        ExpiryDate = DateTime.Today.AddYears(5), BarcodeNumber = "100003",
                        ProfilePicturePath = "/uploads/profiles/facilities-office.png",
                        Address = "88, Jalan Pantai, Tanjung Tokong, 11200 Penang, Malaysia",
                        PhoneCountryCode = "+60", PhoneNumber = "145678901",
                        IsEmailVerified = true, PortalPasswordSalt = salt3,
                        PortalPasswordHash = PasswordHasher.Hash("member123", salt3)
                    }
                );
            }

            if (!db.Facilities.Any())
            {
                db.Facilities.AddRange(
                    new Facility { Name = "Court A", Category = "Court", Type = "Basketball Court", Capacity = 10, Location = "Main Hall" },
                    new Facility { Name = "Court B", Category = "Court", Type = "Badminton Court", Capacity = 4, Location = "Main Hall" },
                    new Facility { Name = "Tennis Court 1", Category = "Court", Type = "Tennis Court", Capacity = 4, Location = "Outdoor Courts" },
                    new Facility { Name = "Squash Court 1", Category = "Court", Type = "Squash Court", Capacity = 2, Location = "Racquet Wing" },
                    new Facility { Name = "Yoga Studio", Category = "Studio", Type = "Yoga Studio", Capacity = 20, Location = "Studio Wing" },
                    new Facility { Name = "Spin Studio", Category = "Studio", Type = "Spin Studio", Capacity = 25, Location = "Studio Wing" },
                    new Facility { Name = "Boxing Studio", Category = "Studio", Type = "Boxing Studio", Capacity = 15, Location = "Studio Wing" },
                    new Facility { Name = "Lap Pool", Category = "Wellness", Type = "Swimming Pool", Capacity = 40, Location = "Aquatic Center", Condition = "Fair" },
                    new Facility { Name = "Sauna Room", Category = "Wellness", Type = "Sauna", Capacity = 8, Location = "Wellness Center" },
                    new Facility { Name = "Steam Room", Category = "Wellness", Type = "Steam Room", Capacity = 8, Location = "Wellness Center" }
                );
            }

            db.SaveChanges();

            // Backfill for databases that were seeded BEFORE these avatar
            // images existed - only fills in records that don't already
            // have a real uploaded photo, so it never clobbers a photo an
            // admin/member has since uploaded.
            EnsureSeedAvatars(db);
        }

        private static readonly Dictionary<string, string> SeedUserAvatars = new()
        {
            ["Leo Tan"] = "/uploads/profiles/leo-tan.png",
            ["Aisha Rahman"] = "/uploads/profiles/dr-aisha-rahman.png",
            ["Facilities Office"] = "/uploads/profiles/facilities-office.png",
        };

        private static void EnsureSeedAvatars(ApplicationDbContext db)
        {
            var changed = false;

            var nextAdminNumber = 1;
            foreach (var admin in db.Admins.OrderBy(a => a.Id))
            {
                if (string.IsNullOrEmpty(admin.AdminId))
                {
                    admin.AdminId = $"A-{nextAdminNumber:D4}";
                    changed = true;
                }
                nextAdminNumber++;

                if (string.IsNullOrEmpty(admin.ProfilePicturePath) && admin.Username == "admin")
                {
                    admin.ProfilePicturePath = "/uploads/admins/admin.png";
                    changed = true;
                }
            }

            foreach (var user in db.Users)
            {
                if (!string.IsNullOrEmpty(user.ProfilePicturePath)) continue;
                if (SeedUserAvatars.TryGetValue(user.Name, out var path))
                {
                    user.ProfilePicturePath = path;
                    changed = true;
                }
            }

            if (changed) db.SaveChanges();
        }
    }
}
