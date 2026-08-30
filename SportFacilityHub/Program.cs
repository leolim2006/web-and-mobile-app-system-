using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Controllers;
using SportFacilityHub.Data;
using SportFacilityHub.Services;
using System.Globalization;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

// ---- EF Core (code-first) against SQL Server Express ----------------------
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ---- Business/service layer (ported from the desktop app's manager classes) --
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IFacilityService, FacilityService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IMaintenanceService, MaintenanceService>();
builder.Services.AddScoped<IUsageService, UsageService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IMemberAuthService, MemberAuthService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddSingleton<IBarcodeGenerator, BarcodeGenerator>();
builder.Services.AddSingleton<ICardScanService, CardScanService>();
builder.Services.AddScoped<IReportService, ReportService>();

// ---- MVC ----------------------------------------------------------------
// Multi-language support (English / Bahasa Melayu / Mandarin): English
// needs no resource file at all - IStringLocalizer returns the key text
// itself when no translated resource matches, and every @Localizer["..."]
// call in this app uses the plain English phrase AS the key, so English is
// simply "whatever's already written." Only Resources/SharedResource.ms.resx
// and Resources/SharedResource.zh-CN.resx carry actual translations.
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization();

// ---- Manual cookie authentication, two independent schemes ----------------
// "Cookies" (default) gates the staff/admin management app.
// "MemberScheme" gates the separate member self-service portal.
// Per the assignment brief, this is hand-rolled cookie auth - NOT the
// ASP.NET Core Identity framework.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "SportFacilityHub.Admin";
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    })
    .AddCookie(MemberAccountController.SchemeName, options =>
    {
        options.Cookie.Name = "SportFacilityHub.Member";
        options.LoginPath = "/MemberAccount/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

// ---- supported languages: English (default), Bahasa Melayu, Mandarin ----------
var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("ms"), new CultureInfo("zh-CN") };
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
};
// The default provider list already includes a cookie provider - this is
// what LanguageController.SetLanguage writes to, and what persists the
// person's choice across every subsequent page (and visit, until the
// cookie expires) without needing to pick again on every load.

var app = builder.Build();

// ---- apply migrations + seed demo data on startup --------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.Migrate();
    DbInitializer.Seed(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRequestLocalization(localizationOptions);
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Entry}/{action=Index}/{id?}");

app.Run();
