SPORT FACILITY HUB - ASP.NET Core MVC + EF Core + SQL Server Express
=====================================================================
Converted from the Python/tkinter "Facilities Hub" desktop app to a web
system for the AMIT2014 Web and Mobile Systems assignment.

WHAT THIS IS
------------
A from-scratch ASP.NET Core MVC rewrite. It reuses the *business logic* and
*data model* of your Python app (database.py's UserManager, FacilityManager,
BookingManager, MaintenanceManager, UsageManager, AuthManager,
StudentAuthManager) but every line of code is new C#/Razor - there is no
Python left anywhere. Two "sides" of the desktop app map to two areas here:

  Desktop app                          ->  Web app
  ------------------------------------------------------------------------
  main.py (staff/admin tkinter app)    ->  Admin area (HomeController,
                                            FacilitiesController,
                                            BookingsController,
                                            UsersController,
                                            MaintenanceController,
                                            UsageController), gated by
                                            AccountController's cookie login
  Separate StudentApp (student portal) ->  Student area (StudentController),
                                            gated by StudentAccountController
  theme.py palette                     ->  wwwroot/css/site.css CSS
                                            variables (same hex values as
                                            LIGHT/DARK) + site.js toggle
                                            (instant swap, no rebuild,
                                            cookie-persisted); navbar is a
                                            fixed dark shell in both modes,
                                            same as theme.py's shared
                                            sidebar colours
  widgets.py's Toast/ToastManager      ->  Bootstrap toasts in a fixed
                                            top-right stack
                                            (Views/Shared/_Layout.cshtml),
                                            auto-dismiss via site.js
  widgets.py's EmptyState              ->  Views/Shared/_EmptyState.cshtml
                                            partial, shown on empty lists
  widgets.py's NavItem active state    ->  .app-navbar .nav-link.active
                                            accent bar in site.css
  barcode_gen.py                       ->  Services/BarcodeGenerator.cs -
                                            real Code128 via ZXing.Net
                                            (bars only, no text, matching
                                            write_text=False), with the
                                            same MD5-seeded pseudo-barcode
                                            fallback if that ever fails.
                                            Served by BarcodeController.
  id_scanner.py                        ->  Services/CardScanService.cs -
                                            same regex patterns/ignore-word
                                            list for OCR field parsing, same
                                            two-independent-passes design
                                            (barcode decode via ZXing.Net,
                                            OCR via Tesseract). Browser
                                            webcam preview/capture lives in
                                            site.js's initIdCardScanner,
                                            wired up on Users/Create.cshtml
                                            (staff "Add User" form) and
                                            posting to ScanController.
  Student/Profile webcam capture       ->  Browser getUserMedia + <canvas>,
                                            posted to
                                            StudentController.UploadProfilePicture
                                            (this one was always a plain
                                            photo capture in both versions,
                                            not a scan)

PROJECT STRUCTURE
-----------------
SportFacilityHub.sln
SportFacilityHub/
  Models/          Entity classes (AppUser, Facility, Booking,
                   MaintenanceLog, UsageLog, Admin) - EF Core code-first,
                   data annotations only (no Fluent API), per the brief.
  Data/            ApplicationDbContext + DbInitializer (seed data)
  Services/        Business logic layer, one interface+class pair per
                   manager, ported from database.py
  ViewModels/      Form/view models with validation attributes
  Controllers/     One controller per module
  Views/           Razor views (Bootstrap 5 via CDN)
  wwwroot/         site.css, site.js, uploaded profile photos

SETUP (Visual Studio 2026)
---------------------------
1. Open SportFacilityHub.sln in Visual Studio 2026.
2. Let NuGet restore the packages listed in SportFacilityHub.csproj
   (Microsoft.EntityFrameworkCore.SqlServer, .Design, .Tools, ZXing.Net,
   ZXing.Net.Bindings.SkiaSharp, SkiaSharp, Tesseract). If your installed
   SDK's EF Core tooling wants a different minor version, just update the
   package versions via the NuGet Package Manager - nothing else in the
   code depends on an exact version.
2b. Download eng.traineddata (needed for the "Scan Student ID Card" OCR
    feature on the Add User page) from:
        https://github.com/tesseract-ocr/tessdata/raw/main/eng.traineddata
    and place it in wwwroot/tessdata/ (a README.txt is already there as a
    placeholder/reminder). Without this file the barcode-decode half of
    the scanner still works fine; only the OCR text fields come back
    blank, with an on-screen note explaining why - same graceful
    degradation as id_scanner.py when Tesseract wasn't installed.
3. Make sure SQL Server Express (or LocalDB) is installed and running.
   Check/update the connection string in appsettings.json if your instance
   name isn't the default "localhost\SQLEXPRESS".
4. Open Tools > NuGet Package Manager > Package Manager Console and run:
       Add-Migration InitialCreate
       Update-Database
   (This is the migration step the brief asks you to demonstrate - it's
   left for you to run rather than pre-generated, the same way you'll do it
   for your own entity changes during development.)
5. Press F5 / Ctrl+F5 to run. The database is seeded automatically on first
   run (see Data/DbInitializer.cs) with sample facilities, users, and a
   default admin account.

LOGIN CREDENTIALS (for demonstration)
--------------------------------------
Staff/Admin login (at /Account/Login):
    Username: admin
    Password: admin123

Student portal login (at /StudentAccount/Login):
    Student ID: 23WMR12345   (seeded student "Leo Tan")
    Password:   <none set yet - type any password of 6+ characters on
                first login and it becomes that student's password from
                then on, exactly like the desktop app's account-claiming
                flow>

WHAT'S IMPLEMENTED
-------------------
Core modules:
  - Security: manual cookie authentication (NOT ASP.NET Core Identity),
    two independent schemes for staff vs. students
  - User Management: CRUD for Student/Faculty/Staff/Admin card records
  - Facility & Resource Management: CRUD, category (Room/Sports/Equipment),
    condition tracking
  - Room / Sports / Equipment Booking: one shared booking engine filtered
    by facility category, with time-slot conflict detection, approve /
    cancel / complete / reschedule workflow, expired-card blocking
  - Facility Usage & Maintenance Management: issue reporting (auto-flags
    facility as Under Maintenance), resolve workflow, check-in/check-out log
  - Student self-service portal: browse, book, view/cancel own bookings,
    change password, profile picture

Additional features (pick your favourites to write up in the report):
  - Light/dark theme toggle, instant + persisted (site.css/site.js)
  - Real Code128 barcode generation per user (ZXing.Net), Users/Details
  - Webcam ID card scanner on the "Add User" form: barcode decode (ZXing.Net)
    + OCR text extraction (Tesseract) auto-fill Name/Student ID/Expiry Date,
    still fully editable before saving
  - Webcam profile-photo capture (getUserMedia + canvas) as well as file
    upload, on the student Profile page
  - Toast notifications (auto-dismissing, stacked) instead of page banners
  - Empty-state placeholders on list pages instead of a bare empty table
  - AJAX student-ID -> suggested email autofill (Users/Create)
  - AJAX "does this Student ID need first-time setup" hint on student login
  - Account-claiming login flow for students (no separate registration form)

LIMITATIONS / SUGGESTED NEXT STEPS
------------------------------------
- The OCR pass needs eng.traineddata present (see step 2b above) - without
  it the feature degrades gracefully rather than crashing, same as the
  python app without a Tesseract install, but you do need to grab that file
  once for the demo.
- The desktop app's BigCalendar / TimeSlotTimeline / DateTimeRangePicker
  custom tkinter widgets were deliberately NOT rebuilt as custom JS/canvas
  widgets - native HTML5 <input type="date"> / <input type="time"> controls
  cover the same functional requirement (picking a date/time) and are more
  accessible and mobile-friendly. If your marking rubric specifically wants
  a visual calendar/timeline picker, that's the one desktop-widget group
  that would need extra work to match visually rather than functionally.
- No email sending is wired up (e.g. for password reset) - the "Additional
  Features" list in the brief has several email-based ideas if you want to
  add one.
- Client-side validation works through jQuery Validation Unobtrusive
  (already wired via _ValidationScriptsPartial); double check it fires
  correctly for the DataAnnotations you add if you extend the models.













"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=SportFacilityHubDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
Add-Migration InitialCreate
Drop-Database
y
Update-Database

