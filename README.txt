================================================================================
 SPORT FACILITY HUB
 An Online Sports Facility Booking and Membership Management System
 AMIT2014 - Web and Mobile Systems
================================================================================

Sport Facility Hub is a web application for a gym/sports centre where members
can browse and book courts, studios, and wellness facilities online, pay
their monthly membership fee, and manage their account - while staff/admin
manage facilities, bookings, members, billing, and view reports.


================================================================================
 1. MODULE CONTENTS
================================================================================

CORE MODULES
------------
- Security Module
  Manual cookie-based authentication (NOT ASP.NET Identity) with two fully
  separate login schemes: Staff/Admin and Member. Role-based access control
  (Member / Staff / Admin) with an Access Denied page for unauthorised access.

- Member Account Module
  Self-registration, login, logout, email OTP verification (with a one-click
  confirmation link), and forgot/reset password - all under the Member
  scheme, independent from Staff/Admin.

- Member (User) Management Module
  Admin CRUD for Member, Staff, and Admin accounts; member self-service
  profile page for editing address/phone; webcam-based ID scanning with OCR
  auto-fill; barcode generation for the membership card.

- Facility & Resource Management Module
  CRUD for facilities (Court / Studio / Wellness categories), condition and
  status tracking, photo upload (or an auto-generated card if no photo is
  set), and a facility showcase carousel on the dashboard/browse pages.

- Booking Management Module
  Create / approve / cancel / complete / reschedule bookings, with conflict
  detection, an interactive calendar and time-slot picker, and booking
  access gated on the member's monthly payment status.

- Facility Maintenance & Usage Log Module
  Issue reporting and resolution workflow, and check-in/check-out logging.

- Billing & Payment Module
  Monthly membership fee (RM120) tracking and payment history. Two simulated
  payment methods: card (with real Luhn checksum, brand detection, and
  expiry/CVV validation) and QR/e-wallet (a genuine self-hosted scan-to-pay
  flow). Automated, printable e-receipts.

- Admin Reporting Module
  Analytics dashboard (facility popularity, hot members, recent payments,
  recent activity, a bookings-by-category pie chart), one-click PDF report
  generation (cover page + executive summary), and the ability to email that
  PDF to any recipient.

- Feedback Module
  A footer-accessible feedback form (title, message, up to 5 photos) open to
  members, staff, and anonymous visitors - Admin accounts cannot submit
  feedback, only review it. Admin gets a full detail view per submission.


ADDITIONAL FEATURES
--------------------
- Multi-language support: English / Bahasa Melayu / Mandarin, translating
  every page including before login (switch with the "ENG" button, top-right
  of any page).
- Sortable table columns everywhere - click a column header to sort A-Z/Z-A
  or ascending/descending numerically.
- Light/dark theme toggle with a persisted preference.
- Live password-strength checklist and show/hide toggle on every password
  field.
- Cross-device auto sign-in: if you click the email confirmation link on a
  different device/tab, the original tab detects it and signs you in too.
- QR code and barcode generation/decoding (membership card, facility
  check-in, QR payment).
- Real SMTP email delivery (via MailKit) for OTP codes and emailed reports.


================================================================================
 2. LOGIN CREDENTIALS (FOR TESTING)
================================================================================

ADMIN ACCOUNT
-------------
  URL:      /Account/Login  (or press "Staff / Admin" on the landing page)
  Username: admin
  Password: admin123
  Role:     Admin  (Admin ID: A-0001)

STAFF ACCOUNT
-------------
  URL:      /Account/Login
  Username: facilitiesoffice
  Password: member123
  Role:     Staff

MEMBER ACCOUNTS
----------------
  URL:      /MemberAccount/Login  (or press "I'm a Member" on the landing page)

  Username: leotan
  Password: member123
  Member ID: M-0001

  Username: aisharahman
  Password: member123
  Member ID: M-0002

(You can also register a brand new member account yourself via "New here?
Create a membership account" on the member login page - it will send a
real confirmation email if SMTP is configured, see Section 3 below.)


================================================================================
 3. SETUP INSTRUCTIONS (STEP BY STEP)
================================================================================

WHAT TO DOWNLOAD / INSTALL FIRST
----------------------------------
  1. Visual Studio 2026 (Community edition is fine)
     - During installation, make sure the ".NET desktop development" and
       "ASP.NET and web development" workloads are ticked.
  2. .NET 10 SDK
     - Usually installed automatically with Visual Studio 2026 above. To
       check, open a terminal/command prompt and run:
           dotnet --version
       It should print a version starting with "10.".
  3. SQL Server Express (LocalDB is enough - it normally comes bundled with
     Visual Studio's "ASP.NET and web development" workload, so you likely
     already have it after step 1).

STEP-BY-STEP: OPENING AND RUNNING THE PROJECT
-------------------------------------------------
  1. Extract the ZIP file to a folder on your computer.

  2. Open the solution:
       - Go into the extracted folder and double-click SportFacilityHub.sln
         (this opens the project in Visual Studio 2026).

  3. Restore NuGet packages:
       - Visual Studio usually does this automatically when you open the
         solution. If not, right-click the solution in Solution Explorer ->
         "Restore NuGet Packages".

  4. Create the database (run these in Visual Studio's Package Manager
     Console - open it via View -> Other Windows -> Package Manager Console):
       PM> Add-Migration InitialCreate
       PM> Update-Database

     (If you make further code changes to any file in the Models/ folder
     later, repeat both commands with a new migration name each time, e.g.
     Add-Migration AddedNewField, then Update-Database again.)

  5. (Optional but recommended) Configure email sending:
       - Open appsettings.json in the project root.
       - Fill in the "Smtp" section with real credentials so OTP emails and
         PDF reports actually get delivered. For Gmail:
           a. Turn on 2-Step Verification on the Gmail account
              (myaccount.google.com/security).
           b. Create an "App Password" at myaccount.google.com/apppasswords.
           c. Put that 16-character app password (not your normal Gmail
              password) into Smtp:Password, and your Gmail address into
              Smtp:Username and Smtp:FromEmail.
       - If you skip this step, the app still works - registration/reset
         will just show the OTP code directly on screen instead of emailing
         it (look for "DevFallbackShowCode" - already set up as a fallback).

  6. (Optional) Configure the QR payment / email-link public URL:
       - The "Payments:PublicBaseUrl" and "App:PublicBaseUrl" settings in
         appsettings.json let the QR payment page and email confirmation
         links work when opened from a phone on a different network. To set
         this up:
           a. Install cloudflared (search "cloudflared download" or run
              "winget install cloudflare.cloudflared" in PowerShell).
           b. Run the project first (see step 7) and note the local port,
              e.g. http://localhost:5000.
           c. In a new terminal, run:
                cloudflared tunnel --url http://localhost:5000
              It will print a public https://....trycloudflare.com URL.
           d. Paste that URL into both "Payments:PublicBaseUrl" and
              "App:PublicBaseUrl" in appsettings.json, then restart the app.
       - If you skip this, QR codes and email links still work as long as
         you open them from the same computer/network the app is running on.

  7. Run the project:
       - Press F5 in Visual Studio (or click the green "Run" button).
       - A browser window will open automatically at the app's local URL
         (e.g. https://localhost:7123).
       - The database is seeded automatically on first run with the demo
         accounts and facilities listed in Section 2.

  ALTERNATIVE: running from the command line instead of Visual Studio:
       > cd SportFacilityHub          (the folder containing the .csproj file)
       > dotnet restore
       > dotnet tool install --global dotnet-ef     (only needed once per computer)
       > dotnet ef migrations add InitialCreate
       > dotnet ef database update
       > dotnet run
     Then open the URL shown in the terminal (e.g. https://localhost:7123)
     in your browser.


================================================================================
 4. HOW TO USE THE SYSTEM
================================================================================

AS A MEMBER
-----------
  1. Log in (or register a new account) via "I'm a Member" on the landing
     page.
  2. Confirm your email using the OTP code or the link sent to your inbox.
  3. Go to "Billing" and pay the RM120 monthly fee (by card or QR) - this
     unlocks booking (you can still browse facilities without paying).
  4. Go to "Browse Facilities", pick one, and use the calendar/time-slot
     picker to make a booking.
  5. Check "My Bookings" to view, or cancel/reschedule an upcoming booking.
  6. Use "Profile" to update your address/phone or change your password.
  7. Use the "Feedback" link in the footer to send feedback (with photos)
     to the admin at any time.

AS STAFF / ADMIN
-----------------
  1. Log in via "Staff / Admin" on the landing page.
  2. "Dashboard" shows an overview of facilities, bookings, and members.
  3. "Facilities" - add/edit/delete facilities, update their condition.
  4. "Members" - add/edit/delete Member/Staff/Admin accounts; view a
     member's payment history and receipts from their details page.
  5. "Bookings" - review, approve, or manage member bookings.
  6. "Maintenance" - log and resolve facility issues; "Check-in / Out" for
     usage logging.
  7. "Report" - view analytics (facility popularity, hot members, recent
     payments/activity, a category pie chart, and member feedback), then
     use "Generate Report (PDF)" to download a formatted report, or "Email
     Report" to send it straight to an email address.

SWITCHING LANGUAGE OR THEME
-----------------------------
  - Click the "🌐 ENG" button (top-right of any page, including before you
    log in) to switch between English, Bahasa Melayu, and Mandarin.
  - Click the moon/sun icon in the navbar to toggle light/dark mode.


================================================================================
 END OF README
================================================================================
