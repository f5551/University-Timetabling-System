using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Infrastructure.Services;
using UniversityTimetablingSystem.SchedulingEngine;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

var dbProvider = builder.Configuration["DbProvider"] ?? "SqlServer";
var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=app.db";
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        opt.UseSqlite(connStr);
    else
        opt.UseSqlServer(connStr);
        
    if (builder.Configuration.GetValue<bool>("Features:EnableTimetableHealthScanner"))
    {
        opt.AddInterceptors(new UniversityTimetablingSystem.Infrastructure.Interceptors.TimetableHealthTrackingInterceptor());
    }
});

builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IDashboardReportService, DashboardReportService>();
builder.Services.AddScoped<IRoleDashboardService, RoleDashboardService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Application.Interfaces.ISmartDashboardService, UniversityTimetablingSystem.Infrastructure.Services.SmartDashboardService>();
builder.Services.AddScoped<ISemesterReportService, SemesterReportService>();
builder.Services.AddScoped<IRoomReportService, RoomReportService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService, UniversityTimetablingSystem.Infrastructure.Services.TimetableApprovalService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.IManualEditValidationService, UniversityTimetablingSystem.Web.Services.ManualEditValidationService>();
builder.Services.AddScoped<ICollegeReportService, CollegeReportService>();
builder.Services.AddScoped<IDepartmentReportService, DepartmentReportService>();
builder.Services.AddScoped<IProgramReportService, ProgramReportService>();
builder.Services.AddScoped<ICourseReportService, CourseReportService>();
builder.Services.AddScoped<IInstructorReportService, InstructorReportService>();
builder.Services.AddScoped<IStudentGroupEffectiveCountService, UniversityTimetablingSystem.Infrastructure.Services.StudentGroupEffectiveCountService>();
builder.Services.AddScoped<IStudentGroupReportService, StudentGroupReportService>();
builder.Services.AddScoped<IInstructorAssignmentService, InstructorAssignmentService>();
builder.Services.AddScoped<Scheduler>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Application.Interfaces.ITimetableActivityService, UniversityTimetablingSystem.Infrastructure.Services.TimetableActivityService>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.Interfaces.IRoomAvailabilityService, UniversityTimetablingSystem.Web.Services.RoomAvailabilityService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.ISchedulingReadinessService, UniversityTimetablingSystem.Web.Services.SchedulingReadinessService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.ILabSplitPreviewService, UniversityTimetablingSystem.Web.Services.LabSplitPreviewService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.IScheduleConflictService, UniversityTimetablingSystem.Web.Services.ScheduleConflictService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.ITimetableIntegrityScannerService, UniversityTimetablingSystem.Web.Services.TimetableIntegrityScannerService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.IReportsService, UniversityTimetablingSystem.Web.Services.ReportsService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Application.Interfaces.INotificationService, UniversityTimetablingSystem.Infrastructure.Services.NotificationService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.ITimetableCoursePreviewService, UniversityTimetablingSystem.Web.Services.TimetableCoursePreviewService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.ITimetableCourseScopeService, UniversityTimetablingSystem.Web.Services.TimetableCourseScopeService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Application.Interfaces.ITimetableDeletionService, UniversityTimetablingSystem.Infrastructure.Services.TimetableDeletionService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Web.Services.ICourseUsageGuardService, UniversityTimetablingSystem.Web.Services.CourseUsageGuardService>();
builder.Services.AddScoped<UniversityTimetablingSystem.Application.Interfaces.ICurrentUserDisplayService, UniversityTimetablingSystem.Infrastructure.Services.CurrentUserDisplayService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opt =>
    {
        opt.LoginPath = "/Account/Login";
        opt.LogoutPath = "/Account/Logout";
        opt.AccessDeniedPath = "/Account/AccessDenied";
        opt.ExpireTimeSpan = TimeSpan.FromHours(8);
        opt.Cookie.HttpOnly = true;
        opt.Cookie.SameSite = SameSiteMode.Lax;
        opt.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

// Localization (EN / AR) - cookie-based culture switch.
builder.Services.Configure<RequestLocalizationOptions>(opt =>
{
    var supported = new[] { new CultureInfo("en"), new CultureInfo("ar") };
    opt.DefaultRequestCulture = new RequestCulture("en");
    opt.SupportedCultures = supported;
    opt.SupportedUICultures = supported;
    opt.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Account/Error");
    app.UseHsts();
}

if (builder.Configuration.GetValue<bool>("UseHttpsRedirection", true))
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();

var locOptions = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<RequestLocalizationOptions>>().Value;
app.UseRequestLocalization(locOptions);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await SeedData.InitializeAsync(db);
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Seed failed. Run 'Update-Database' from Package Manager Console.");
    }
}

app.Run();


