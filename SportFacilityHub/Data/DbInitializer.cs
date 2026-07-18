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
                        BarcodeNumber = "100001"
                    },
                    new AppUser
                    {
                        Name = "Dr. Aisha Rahman", Role = "Faculty", Email = "aisha@uni.edu",
                        StudentId = "24FAC12345", ExpiryDate = new DateTime(2026, 12, 31),
                        BarcodeNumber = "100002"
                    },
                    new AppUser
                    {
                        Name = "Facilities Office", Role = "Admin", Email = "facilities@uni.edu",
                        StudentId = "24ADM12345", ExpiryDate = new DateTime(2026, 12, 31),
                        BarcodeNumber = "100003"
                    }
                );
            }

            if (!db.Facilities.Any())
            {
                db.Facilities.AddRange(
                    new Facility { Name = "LR-101", Category = "Room", Type = "Lecture Hall", Capacity = 120, Location = "Block A" },
                    new Facility { Name = "Classroom 3B", Category = "Room", Type = "Classroom", Capacity = 40, Location = "Block B" },
                    new Facility { Name = "Comp Lab 2", Category = "Room", Type = "Lab", Capacity = 30, Location = "Block C" },
                    new Facility { Name = "Main Gym", Category = "Sports", Type = "Gym", Capacity = 60, Location = "Sports Complex" },
                    new Facility { Name = "Badminton Court 1", Category = "Sports", Type = "Court", Capacity = 4, Location = "Sports Complex" },
                    new Facility { Name = "Swimming Pool", Category = "Sports", Type = "Pool", Capacity = 50, Location = "Sports Complex", Condition = "Fair" },
                    new Facility { Name = "Field A", Category = "Sports", Type = "Field", Capacity = 22, Location = "Outdoor Grounds" },
                    new Facility { Name = "Projector #1", Category = "Equipment", Type = "Projector", Capacity = 1, Location = "AV Store" },
                    new Facility { Name = "Laptop Set (x10)", Category = "Equipment", Type = "Laptop", Capacity = 10, Location = "IT Store" },
                    new Facility { Name = "Oscilloscope", Category = "Equipment", Type = "Lab Instrument", Capacity = 1, Location = "Electronics Lab" }
                );
            }

            db.SaveChanges();
        }
    }
}
