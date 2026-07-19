using SportFacilityHub.Models;
using SportFacilityHub.Services;

namespace SportFacilityHub.Data
{
    /// <summary>
    /// Seeds demo data on first run, equivalent to Database._seed_data() and
    /// AuthManager._seed_default_admin() in the python app. Called once from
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
                db.Users.AddRange(
                    new AppUser
                    {
                        Name = "Leo Tan", Role = "Student", Email = "leo@uni.edu",
                        StudentId = "23WMR12345", ExpiryDate = new DateTime(2026, 12, 31),
                        BarcodeNumber = "100001", ProfilePicturePath = "/uploads/profiles/leo-tan.png"
                    },
                    new AppUser
                    {
                        Name = "Dr. Aisha Rahman", Role = "Faculty", Email = "aisha@uni.edu",
                        StudentId = "24FAC12345", ExpiryDate = new DateTime(2026, 12, 31),
                        BarcodeNumber = "100002", ProfilePicturePath = "/uploads/profiles/dr-aisha-rahman.png"
                    },
                    new AppUser
                    {
                        Name = "Facilities Office", Role = "Admin", Email = "facilities@uni.edu",
                        StudentId = "24ADM12345", ExpiryDate = new DateTime(2026, 12, 31),
                        BarcodeNumber = "100003", ProfilePicturePath = "/uploads/profiles/facilities-office.png"
                    }
                );
            }

            if (!db.Facilities.Any())
            {
                db.Facilities.AddRange(
                    new Facility { Name = "LR-101", Category = "Room", Type = "Lecture Hall", Capacity = 120, Location = "Block A", ImagePath = "/uploads/facilities/lr-101.png" },
                    new Facility { Name = "Classroom 3B", Category = "Room", Type = "Classroom", Capacity = 40, Location = "Block B", ImagePath = "/uploads/facilities/classroom-3b.png" },
                    new Facility { Name = "Comp Lab 2", Category = "Room", Type = "Lab", Capacity = 30, Location = "Block C", ImagePath = "/uploads/facilities/comp-lab-2.png" },
                    new Facility { Name = "Main Gym", Category = "Sports", Type = "Gym", Capacity = 60, Location = "Sports Complex", ImagePath = "/uploads/facilities/main-gym.png" },
                    new Facility { Name = "Badminton Court 1", Category = "Sports", Type = "Court", Capacity = 4, Location = "Sports Complex", ImagePath = "/uploads/facilities/badminton-court-1.png" },
                    new Facility { Name = "Swimming Pool", Category = "Sports", Type = "Pool", Capacity = 50, Location = "Sports Complex", Condition = "Fair", ImagePath = "/uploads/facilities/swimming-pool.png" },
                    new Facility { Name = "Field A", Category = "Sports", Type = "Field", Capacity = 22, Location = "Outdoor Grounds", ImagePath = "/uploads/facilities/field-a.png" },
                    new Facility { Name = "Projector #1", Category = "Equipment", Type = "Projector", Capacity = 1, Location = "AV Store", ImagePath = "/uploads/facilities/projector-1.png" },
                    new Facility { Name = "Laptop Set (x10)", Category = "Equipment", Type = "Laptop", Capacity = 10, Location = "IT Store", ImagePath = "/uploads/facilities/laptop-set.png" },
                    new Facility { Name = "Oscilloscope", Category = "Equipment", Type = "Lab Instrument", Capacity = 1, Location = "Electronics Lab", ImagePath = "/uploads/facilities/oscilloscope.png" }
                );
            }

            db.SaveChanges();

            // Backfill for databases that were seeded BEFORE these images
            // existed (e.g. your existing local DB) - only fills in
            // records that don't already have a real uploaded photo, so
            // it never clobbers a photo an admin/student has since uploaded.
            EnsureSeedFacilityImages(db);
            EnsureSeedAvatars(db);
        }

        private static readonly Dictionary<string, string> SeedUserAvatars = new()
        {
            ["Leo Tan"] = "/uploads/profiles/leo-tan.png",
            ["Dr. Aisha Rahman"] = "/uploads/profiles/dr-aisha-rahman.png",
            ["Facilities Office"] = "/uploads/profiles/facilities-office.png",
        };

        private static void EnsureSeedAvatars(ApplicationDbContext db)
        {
            var changed = false;

            foreach (var admin in db.Admins)
            {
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

        private static readonly Dictionary<string, string> SeedFacilityImages = new()
        {
            ["LR-101"] = "/uploads/facilities/lr-101.png",
            ["Classroom 3B"] = "/uploads/facilities/classroom-3b.png",
            ["Comp Lab 2"] = "/uploads/facilities/comp-lab-2.png",
            ["Main Gym"] = "/uploads/facilities/main-gym.png",
            ["Badminton Court 1"] = "/uploads/facilities/badminton-court-1.png",
            ["Swimming Pool"] = "/uploads/facilities/swimming-pool.png",
            ["Field A"] = "/uploads/facilities/field-a.png",
            ["Projector #1"] = "/uploads/facilities/projector-1.png",
            ["Laptop Set (x10)"] = "/uploads/facilities/laptop-set.png",
            ["Oscilloscope"] = "/uploads/facilities/oscilloscope.png",
        };

        private static void EnsureSeedFacilityImages(ApplicationDbContext db)
        {
            var changed = false;
            foreach (var facility in db.Facilities)
            {
                if (!string.IsNullOrEmpty(facility.ImagePath)) continue;
                if (SeedFacilityImages.TryGetValue(facility.Name, out var path))
                {
                    facility.ImagePath = path;
                    changed = true;
                }
            }
            if (changed) db.SaveChanges();
        }
    }
}
