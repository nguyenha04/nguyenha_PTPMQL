
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Models.Entities;
using DemoMVC.Services;

var builder = WebApplication.CreateBuilder(args);

// =====================================================
// 1. CẤU HÌNH KẾT NỐI DATABASE SQLITE
// =====================================================

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException(
            "Connection string 'DefaultConnection' not found.")
    ));

// =====================================================
// 2. CẤU HÌNH ASP.NET CORE IDENTITY
// =====================================================

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Password
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // User
        options.User.RequireUniqueEmail = true;

        // Bắt buộc xác nhận email trước khi đăng nhập
        options.SignIn.RequireConfirmedEmail = true;
        options.SignIn.RequireConfirmedAccount = true;

        // Lockout
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// =====================================================
// 3. CẤU HÌNH COOKIE ĐĂNG NHẬP
// =====================================================

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";

    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// =====================================================
// 4. CẤU HÌNH EMAIL SMTP
// =====================================================

// Đọc cấu hình EmailSettings từ User Secrets
// hoặc Environment Variables
builder.Services.Configure<EmailSettings>(
    builder.Configuration.GetSection("EmailSettings"));

// Đăng ký dịch vụ gửi email
builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();

// =====================================================
// 5. ĐĂNG KÝ MVC VÀ PHÂN QUYỀN ĐỘNG
// =====================================================

builder.Services.AddScoped<DynamicAuthorizationFilter>();
builder.Services.AddScoped<StudentCodeGenerator>();
builder.Services.AddSingleton<IActionPermissionCatalog, ActionPermissionCatalog>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<DataImportService>();
builder.Services.AddControllersWithViews(options =>
    options.Filters.AddService<DynamicAuthorizationFilter>());

// =====================================================
// 6. KHỞI TẠO ỨNG DỤNG
// =====================================================

var app = builder.Build();

await SeedData.InitializeAsync(app.Services);

// =====================================================
// 7. CẤU HÌNH HTTP REQUEST PIPELINE
// =====================================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

// Authentication phải đứng trước Authorization
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Định tuyến MVC mặc định
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// =====================================================
// 8. CHẠY ỨNG DỤNG
// =====================================================

app.Run();
