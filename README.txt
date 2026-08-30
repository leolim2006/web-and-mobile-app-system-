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
Registration confirmation and password reset both email a 6-digit code.

IMPORTANT: email sending now uses the MailKit NuGet package, not the
built-in System.Net.Mail.SmtpClient used in an earlier version of this
project - SmtpClient is a legacy .NET component with well-documented,
widely-reported problems negotiating modern TLS/authentication against
Gmail, Outlook, and most other real providers, which is almost certainly
why it "still couldn't work" before even with correct-looking credentials.
MailKit is the standard fix for exactly this. Do a NuGet restore after
pulling this update so the new package downloads.

Fill in appsettings.json:

    "Smtp": {
      "Host": "smtp.gmail.com",
      "Port": "587",
      "Username": "youraddress@gmail.com",
      "Password": "your-16-char-app-password",
      "FromEmail": "youraddress@gmail.com",
      "FromName": "Sport Facility Hub",
      "DevFallbackShowCode": "true"
    }

STEP-BY-STEP FOR GMAIL (the most common choice):
  1. Go to myaccount.google.com/security
  2. Turn on "2-Step Verification" if it isn't already on - Gmail REQUIRES
     this before it'll let you create an App Password, and normal account
     passwords are blocked for SMTP entirely once 2FA is possible.
  3. Go to myaccount.google.com/apppasswords
  4. Create one named "Sport Facility Hub" - Gmail gives you a 16-character
     password like "abcd efgh ijkl mnop"
  5. Put that (spaces removed) in Smtp:Password - NOT your real Gmail
     login password, which will never work here.
  6. Smtp:Username is your full Gmail address, Smtp:Host stays
     smtp.gmail.com, Smtp:Port stays 587.

IF IT STILL DOESN'T WORK, check the Output window / console in Visual
Studio - the error is now much more specific than before:
  - "SMTP server rejected the login" -> wrong Username/Password, or you're
    using a real password instead of an App Password.
  - "Could not connect to smtp.gmail.com:587" -> your network is blocking
    outbound SMTP. This is common on some university Wi-Fi, corporate
    networks, and even some home ISPs. Try a personal hotspot/mobile data
    to confirm - if it works there, it's a network block, not a config
    problem. You can also try Port 465 instead of 587 (some networks only
    block one of the two).
  - "Lost connection to the SMTP server" -> usually antivirus or a VPN
    intercepting the connection - try temporarily disabling either to test.
  - Nothing logged at all / still shows the on-screen fallback code ->
    Smtp:Host, Username, or Password is still blank - double check
    appsettings.json was actually saved and the app was restarted after
    editing it (settings are only read at startup / per-request from the
    file, but some IDEs cache a build - do a full Rebuild if in doubt).

ALTERNATIVE - Mailtrap (recommended if you just want to prove the feature
works without emailing real people): sign up free at mailtrap.io, open
Email Testing > My Inbox > SMTP Settings, and paste the Host/Username/
Password it gives you. Every email lands in a fake inbox you view in your
browser - nothing ever reaches a real address, so there's no risk of
misconfiguring something and spamming someone during testing/marking.

If "Host" is left blank, or the send fails for any reason, the app doesn't
crash - it fails soft and, because DevFallbackShowCode is "true" by
default, shows the OTP code directly on the confirm-email/reset-password
page so you can still demo and test the feature without real email
delivery configured. Set DevFallbackShowCode to "false" before actually
deploying this anywhere.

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

AUTO-LOGIN + CLICKABLE OTP EMAILS (new)
--------------------------------------------
Registration, email confirmation, and password reset all end by signing
the member straight in and landing on their Dashboard - no re-typing
credentials right after proving who you are.

OTP emails are now HTML with a big clickable button (in addition to the
plain code, for email clients that strip links/buttons). Clicking the
button opens the relevant page with the code already filled in and
pre-validated - you'll see a green checkmark next to the code field
immediately. For registration specifically, if the account already has a
password (self-registered), clicking the link confirms and signs you in
immediately with no extra click at all.

This needs a new "App:PublicBaseUrl" setting in appsettings.json (same
idea as Payments:PublicBaseUrl) - a URL a browser on ANY device can reach,
so the button in the email actually works wherever it's opened. If you're
already running a cloudflared/ngrok tunnel for the QR payment feature, you
can reuse that exact same URL here. Leaving it blank just means the emails
fall back to code-only (still fully functional, just no clickable button).

Also fixed: registering again with the same username+email as an
abandoned, never-confirmed signup now resends a fresh confirmation link to
that same account instead of blocking with "username already taken" -
this was a dead-end for anyone who closed the tab before confirming.

MEMBER CONTACT DETAILS (new)
--------------------------------
AppUser gained Address, PhoneCountryCode (dropdown of ~50 countries), and
PhoneNumber (validated, digits only) - managed from the admin's Add/Edit
Member forms, shown read-only on the member's own Profile page. These are
optional (self-registration doesn't collect them) - an admin fills them in
later. This needs a fresh migration (Add-Migration, Update-Database) since
it's new columns on the Users table.

EMAIL CONFIRMATION AUTO-ADVANCE (new)
--------------------------------------------
The Confirm Email waiting page now polls quietly every 5 seconds (a plain
text status line, no spinner) to check whether the account got confirmed
some other way - e.g. the person clicked the button in their email on
their phone instead of typing the code into this exact browser tab. The
moment that happens, this page signs itself in and moves straight to the
Dashboard - nobody has to come back to the original tab and manually type
anything if they'd rather just tap the email button.

MULTI-LANGUAGE SUPPORT: ENGLISH / BAHASA MELAYU / MANDARIN (new)
------------------------------------------------------------------------
Every page in the app - including the login/register/forgot-password
pages before you're even signed in - has a "🌐 ENG" button (top-right).
Click it to pick Bahasa Melayu or Mandarin (中文), and the ENTIRE page
translates immediately: navbar, footer, buttons, form labels, table
headers, error messages, everything. The choice is remembered (via a
cookie) across every other page and your next visit, so you only pick it
once.

HOW IT'S BUILT (the proper ASP.NET Core way, not a JS hack):
  - Uses the built-in ASP.NET Core localization system: IStringLocalizer +
    .resx resource files + RequestLocalizationOptions - this is the
    standard technique taught for "globalization and localization" and
    should score accordingly against that criterion in the assignment
    brief.
  - Resources/SharedResource.ms.resx and Resources/SharedResource.zh-CN.resx
    hold ~300 translated phrases each. English needs NO resource file at
    all - IStringLocalizer just returns the key text unchanged when no
    translation matches, and every @Localizer["..."] call in the code uses
    the literal English phrase as its own key.
  - LanguageController.SetLanguage writes the culture to a cookie
    (CookieRequestCultureProvider) - this is what every subsequent
    request's UseRequestLocalization middleware reads to pick the
    language, so switching really is just one cookie write.
  - Views/Shared/_LanguageSwitcher.cshtml is the dropdown itself, included
    in both _Layout.cshtml (main app) and _AuthLayout.cshtml (login/
    register/etc.) - plus its own copy on the two phone-facing QR payment
    pages (ConfirmQr, QrReceipt) since those don't share either layout.

COVERAGE: every view in the project uses @Localizer[...] - all CRUD forms
(Facilities/Members/Bookings), all list/table pages, both dashboards, the
entire member portal, all billing/payment/receipt pages, and every auth
page. If you add a brand new page later, follow the same pattern: wrap
visible text in @Localizer["Your English Text Here"], then add a matching
<data name="Your English Text Here"> entry with the translation to both
Resources/SharedResource.ms.resx and Resources/SharedResource.zh-CN.resx.

Translations were done by AI (Bahasa Melayu and Mandarin) and are
functionally solid, but weren't reviewed by a native speaker - worth a
quick read-through by a Malay/Mandarin-speaking teammate before treating
the wording as publication-quality, especially for the report screenshots.

ADMIN REPORT PAGE (new - replaces the Email Test nav link)
------------------------------------------------------------------
The old "Email Test" nav item is now "📊 Report" - a full reporting
dashboard covering:
  - Facility popularity (bookings per facility, most-booked first)
  - Bookings-by-category pie chart (drawn server-side with SkiaSharp -
    the same library already used for QR/barcode generation - so the
    on-screen chart and the PDF chart are guaranteed to be identical)
  - Hot Members (most active members by booking count)
  - Recent Payments
  - Recent Changes (a combined activity feed of newly created bookings
    and newly reported maintenance issues, since there's no separate
    audit-log table)
  - Recent Feedback (see below)

Two buttons:
  - "Generate Report (PDF)" - downloads the same data as a formatted PDF,
    built with QuestPDF (Community license, free - set in Program.cs).
  - "Email Report" - opens a small dialog to type in a recipient address,
    then emails that same PDF as an attachment via the existing MailKit
    SMTP setup.

The old Email Test / SMTP diagnostics page still exists (at
/Diagnostics/EmailTest) for troubleshooting - it's just no longer in the
navbar since Report took that slot. Open it directly by URL if you need it.

SORTABLE TABLE COLUMNS (new)
--------------------------------
Every table on every page can now be sorted by clicking a column header -
click once for ascending (A-Z / 1-100), click again for descending (Z-A /
100-1). This is applied automatically site-wide (site.js scans for every
`.table` on page load) - no per-page setup, and no changes needed if you
add more tables later. Columns with an empty header (typically an actions
column of buttons) are automatically skipped since there's nothing
meaningful to sort there.

FEEDBACK (new, updated)
--------------------------
The footer's "Feedback" link (visible on every page, including before
login) opens a small popup: a title field, a message box (up to 500
words), and up to 5 photo attachments. Available to members, staff, and
anonymous visitors - but NOT Admin accounts, who manage feedback rather
than submit it (the link/modal don't even render for a logged-in Admin,
and the server rejects a direct POST from one too, in case someone tries
bypassing the UI).

On the admin Report page, each feedback item has a "View" button opening
a details popup with the full title, submitted-by name, the exact date
AND time, the complete message, and a clickable photo gallery.

This needs a fresh migration (Add-Migration, Update-Database) - two new
tables, Feedback and FeedbackImage (Feedback also gained a Title column
since the last version, in case you already migrated Feedback once).

DEMO CREDENTIALS HINT REMOVED FROM LOGIN PAGE
------------------------------------------------------------
The "Default demo account: admin / admin123" text has been removed from
the visible staff/admin login page. The credentials themselves are
unchanged - they're documented here in this README instead, which is
where the brief actually requires them to be listed anyway (Section 6.0:
"Provide the login credentials for different user accounts of different
roles for testing your system").

PDF REPORT - NOW A PROPER FORMAL REPORT (updated)
------------------------------------------------------------
The "Generate Report (PDF)" output was rebuilt to actually look like a
report you'd hand to management, not a printout of the web page:
  - A cover page: logo, "Sport Facility Hub - Administrative Report"
    title, generation date, "Prepared by: [admin username]", and a
    CONFIDENTIAL marking.
  - An Executive Summary with headline numbers (total facilities, total
    members, total bookings, bookings this month, revenue this month,
    total feedback received) shown as bordered summary cards.
  - Every table now has a shaded header row and alternating row shading,
    with proper section dividers and consistent typography instead of
    plain unstyled text.
  - Footer on every content page: "Sport Facility Hub - Confidential" and
    "Page X of Y".
  - Feedback entries in the PDF now include their titles.
