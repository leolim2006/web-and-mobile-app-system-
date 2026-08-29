SPORT FACILITY HUB - ASP.NET Core MVC + EF Core + SQL Server Express
=====================================================================
A standalone real-world gym/sports facility booking system (courts, group
fitness studios, pool/sauna/steam room) with member self-registration,
email/OTP account confirmation and password reset, and admin-assisted
member registration.

WHAT CHANGED IN THIS PASS
---------------------------
This used to be a university facility system (Student/Faculty ID cards).
It's now a real gym:
  - "Student" is now "Member" everywhere (MemberController, MemberAccount-
    Controller, MemberAuthService, Views/Member, Views/MemberAccount).
  - The old university-style Student ID (23WMR12345) is now a Membership ID
    in the format M-0001, auto-assigned sequentially. It's for identifying
    the member (barcode/QR check-in, admin lookups) - it is NOT a login
    credential.
  - Login now uses a separate Username, chosen by the member (or suggested
    from their name when an admin adds them) - completely independent of
    their Membership ID.
  - Facilities are now real standalone gym facilities: Basketball/Badminton/
    Tennis/Squash courts, Yoga/Spin/Boxing studios, and a Lap Pool/Sauna/
    Steam Room under a "Wellness" category (see Data/DbInitializer.cs).
  - Members can self-register (name, email, username, password) and must
    confirm their email with a 6-digit OTP code before they can log in.
  - Forgot/reset password also goes through an emailed OTP code.
  - Admins can add a member directly (Users/Create) and optionally email
    them an activation code, so the admin never has to know or set the
    member's password - the member picks their own during activation.

THIS NEEDS A FRESH DATABASE
------------------------------
The data model changed enough (MemberId format, new Username/password/
OTP fields, dropped Faculty role, new OtpCode table, renamed Facility
categories) that your existing database from before this change will not
match. Do this:
  1. In Package Manager Console: Drop-Database
  2. Delete the Migrations folder in Solution Explorer.
  3. Add-Migration InitialCreate
  4. Update-Database
This gives you a clean database seeded with the new gym facilities and
demo members (see credentials below).

EMAIL / OTP SETUP (Smtp section in appsettings.json)
-------------------------------------------------------
Registration confirmation and password reset both email a 6-digit code
using plain SMTP (System.Net.Mail - no extra package needed). Fill in:

    "Smtp": {
      "Host": "smtp.gmail.com",
      "Port": "587",
      "EnableSsl": "true",
      "Username": "youraddress@gmail.com",
      "Password": "your-app-password",
      "FromEmail": "youraddress@gmail.com",
      "FromName": "Sport Facility Hub",
      "DevFallbackShowCode": "true"
    }

For Gmail specifically, you need an "App Password" (Google Account >
Security > 2-Step Verification > App passwords) - your normal Gmail
password will NOT work here. Outlook/other providers have their own SMTP
host/port - check their docs.

If "Host" is left blank, or the send fails for any reason (wrong
credentials, no internet, etc.), the app doesn't crash - it fails soft and,
because DevFallbackShowCode is "true" by default, shows the OTP code
directly on the confirm-email/reset-password page so you can still demo
and test the feature without real email delivery configured. Set
DevFallbackShowCode to "false" before actually deploying this anywhere.

PROJECT STRUCTURE
-----------------
SportFacilityHub.sln
SportFacilityHub/
  Models/          AppUser (Member/Staff/Admin), Facility, Booking,
                   MaintenanceLog, UsageLog, Admin, OtpCode - EF Core
                   code-first, data annotations only (no Fluent API).
  Data/            ApplicationDbContext + DbInitializer (seed data)
  Services/        Business logic layer - UserService, FacilityService,
                   BookingService, MaintenanceService, UsageService,
                   AuthService (staff), MemberAuthService (member
                   registration/login/OTP), EmailService (SMTP)
  ViewModels/      Form/view models with validation attributes
  Controllers/     One controller per module
  Views/           Razor views (Bootstrap 5 via CDN)
  wwwroot/         site.css, site.js, images, uploaded photos

SETUP (Visual Studio 2026)
---------------------------
1. Open SportFacilityHub.sln in Visual Studio 2026.
2. Let NuGet restore the packages listed in SportFacilityHub.csproj
   (Microsoft.EntityFrameworkCore.SqlServer, .Design, .Tools, ZXing.Net,
   ZXing.Net.Bindings.SkiaSharp, SkiaSharp, Tesseract).
2b. Download eng.traineddata (needed for the "Scan ID / Registration Form"
    OCR feature on the Add Member page) from:
        https://github.com/tesseract-ocr/tessdata/raw/main/eng.traineddata
    and place it in wwwroot/tessdata/. Without it, barcode decoding still
    works fine; only the OCR name/expiry-date fields come back blank with
    an on-screen note explaining why.
3. Make sure SQL Server Express or LocalDB is running, and check the
   connection string in appsettings.json matches your instance
   (defaults to "(localdb)\mssqllocaldb").
4. Fill in the Smtp section in appsettings.json (see above) - or leave it
   blank and rely on the dev fallback code shown on screen.
5. In Package Manager Console: Add-Migration InitialCreate, then
   Update-Database (see "THIS NEEDS A FRESH DATABASE" above if upgrading
   from an earlier version of this project).
6. Press F5 / Ctrl+F5 to run.

LOGIN CREDENTIALS (for demonstration)
--------------------------------------
Staff/Admin login (at /Account/Login):
    Username: admin
    Password: admin123

Member portal login (at /MemberAccount/Login) - two seeded demo members,
both pre-verified so you can log straight in without going through OTP:
    Username: leotan          Password: member123   (Leo Tan, M-0001)
    Username: aisharahman     Password: member123   (Aisha Rahman, M-0002)

To see the actual registration/OTP flow, click "Create a membership
account" on the member login page and register a brand-new account.

WHAT'S IMPLEMENTED
-------------------
Core modules:
  - Security: manual cookie authentication (NOT ASP.NET Core Identity),
    two independent schemes for staff vs. members
  - Member/Staff/Admin directory management (admin side)
  - Member self-registration with email OTP confirmation
  - Forgot/reset password via emailed OTP code
  - Admin-assisted registration: add a member + optionally email them an
    activation code so they set their own password
  - Facility & Resource Management: CRUD, category (Court/Studio/Wellness),
    condition tracking
  - Booking: one shared booking engine across all facility categories,
    with a calendar + click-to-book time-slot picker, conflict detection,
    approve/cancel/complete/reschedule workflow (reschedule blocked inside
    3 hours of the start time or once it's already happened/completed),
    expired-membership blocking, and no booking a time already in the past
  - Facility Usage & Maintenance Management: issue reporting (auto-flags
    facility as Under Maintenance), resolve workflow, check-in/check-out log
  - Member self-service portal: browse, book, view/cancel own bookings,
    change password, profile picture

Additional features:
  - Light/dark theme toggle, instant + persisted
  - Real Code128 barcode generation per member (ZXing.Net)
  - Webcam ID/registration-form scanner on the "Add Member" form
  - Webcam profile-photo capture as well as file upload
  - Toast notifications, empty-state placeholders
  - Facility showcase carousel (real photo or a generated gradient card per
    category/type when no photo is uploaded)
  - Logo + brand panel on login screens, avatars in the nav/member list

LIMITATIONS / SUGGESTED NEXT STEPS
------------------------------------
- The OCR pass needs eng.traineddata present (see step 2b above).
- SMTP needs real credentials to actually deliver email; without them, the
  dev fallback keeps the feature demoable but isn't representative of a
  real deployment - mention this trade-off in your report if relevant.
- The desktop app's custom calendar/timeline widgets were rebuilt as a real
  clickable calendar + time-slot picker (see wwwroot/js/booking-picker.js),
  not just plain date/time inputs.
- Client-side validation works through jQuery Validation Unobtrusive.

BILLING / MEMBERSHIP PAYMENTS (new)
--------------------------------------
Members must pay a RM120/month membership fee before they can book anything
- they can still browse facilities while unpaid, they just get redirected
to Billing when they try to book. Two payment methods:

  - Card (Visa/Mastercard/Amex) - Services/CardValidator.cs does the same
    checks a real checkout page does before ever calling a payment gateway:
    Luhn checksum, brand detection by IIN range, expiry, CVV length. Only
    the last 4 digits + brand are ever stored (never the full number).

  - QR code (TNG-style scan-to-confirm) - this is the direct C# port of
    your order_qr_view.php + cloudflared tunnel flow:
      1. Member clicks "Pay by QR" -> Services/PaymentService.cs creates a
         Pending payment with a random TransactionRef, and
         BillingController builds a URL: {PublicBaseUrl}/Billing/ConfirmQr/{ref}
      2. That URL gets turned into an actual QR image (Controllers/
         BarcodeController.cs's new ForContent action, using the same
         ZXing.Net encoder already in the project - just QR_CODE instead
         of CODE_128).
      3. A phone scans it, opens the URL, and sees a simple "Approve
         Payment" page (Views/Billing/ConfirmQr.cshtml) - this route is
         [AllowAnonymous] since the phone isn't expected to already be
         logged into the member portal session running on your computer.
      4. Tapping Approve marks the payment Paid. The original browser tab
         (PayQr.cshtml) polls every 2 seconds and auto-redirects once it
         sees the payment went through - no manual refresh needed.

  IMPORTANT - a real bank/e-wallet network is NOT involved anywhere in
  this: no money actually moves. That's true of your PHP version too - the
  QR just encodes a URL to YOUR OWN server, and "confirming" it just flips
  a database flag. That part is completely real and working end to end;
  what's simulated is the money movement, same as your original project.

  To actually get real money moving through TNG eWallet specifically, you'd
  need to register as a merchant with a Malaysian payment gateway that
  supports it (e.g. ToyyibPay, Billplz, senangPay, iPay88) - they handle
  the real bank/e-wallet integration and hand your app a webhook when a
  real payment clears. That's a materially bigger undertaking (business
  registration, KYC, gateway API integration) that's out of scope here,
  but worth mentioning in your report as "the production version of this
  would integrate with X" if your rubric rewards that kind of awareness.

  HOW TO ACTUALLY SCAN THE QR FROM A PHONE (same idea as your cmd/cloudflared steps):
    1. Run the app in Visual Studio as usual (F5) - note the localhost URL
       it opens (e.g. https://localhost:7123).
    2. Install cloudflared: https://github.com/cloudflare/cloudflared/releases
       (or "winget install cloudflare.cloudflared" in PowerShell).
    3. Open a NEW terminal (cmd/PowerShell) and run:
           cloudflared tunnel --url http://localhost:PORT
       using your app's actual HTTP port (not the HTTPS one - simplest to
       run the app on plain http for this). It prints a public URL like
       https://random-words-1234.trycloudflare.com
    4. Paste that URL into appsettings.json's Payments:PublicBaseUrl, e.g.:
           "Payments": { "PublicBaseUrl": "https://random-words-1234.trycloudflare.com" }
    5. Restart the app so the new setting is picked up, go to Billing ->
       Pay by QR, and scan it with any phone on any network - it'll load
       the confirm page through the tunnel, exactly like your PHP version.
    6. Leave the cloudflared terminal window open the whole time you're
       demoing this - closing it kills the tunnel.

  Without a tunnel configured, the QR still works if you scan it from a
  phone on the SAME Wi-Fi as your PC and it's reachable at your PC's LAN
  IP - or just click the plain-text link shown under the QR to test on the
  same machine without a phone at all.

RECEIPTS (new)
------------------
Every successful payment (card or QR) generates a proper printable receipt
(Views/Shared/_ReceiptContent.cshtml) - receipt number, date, member,
billing period, masked card/phone details, and total, with a "Print
Receipt" button (uses the browser's print dialog, with a dedicated print
stylesheet in site.css so the navbar/footer don't show up on the printout).

  - Members see it immediately after paying, and can revisit any past
    receipt from Billing > Payment History > "View Receipt".
  - The phone that scans a QR code sees its own receipt immediately after
    tapping "Pay Now" (no login required on the phone).
  - Admins can view (and print) any member's receipts from Users > [member]
    > Membership Billing > "View".

NOTE ON THE QR PHONE-NUMBER STEP
------------------------------------
The QR confirm page now just asks for a phone number and a single "Pay Now"
button (no separate Approve/Cancel step) - matching how a real e-wallet
scan-to-pay screen feels, while staying clear this is a simulated payment
(phone number is stored on the Payment record, shown on the receipt, but
not validated against any real telco or e-wallet account).
