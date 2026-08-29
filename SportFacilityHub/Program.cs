using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Controllers;
using SportFacilityHub.Data;
using SportFacilityHub.Services;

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

// ---- MVC ----------------------------------------------------------------
builder.Services.AddControllersWithViews();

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
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Entry}/{action=Index}/{id?}");

app.Run();
