
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;

var builder = WebApplication.CreateBuilder(args);

// 1. Cấu hình kết nối Database SQLite
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException(
            "Connection string 'DefaultConnection' not found.")
    ));

// 2. Đăng ký MVC
builder.Services.AddControllersWithViews();

var app = builder.Build();

// 3. KIỂM TRA DỮ LIỆU DATABASE (TẠM THỜI)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    Console.WriteLine("\n========== KIỂM TRA DATABASE ==========");

    // Đếm số lượng sinh viên
    var count = await db.Students.CountAsync();

    Console.WriteLine($"Tổng số sinh viên: {count}");

    // Lấy danh sách sinh viên
    var students = await db.Students
        .AsNoTracking()
        .Select(s => new
        {
            s.StudentCode,
            s.FullName
        })
        .ToListAsync();

    Console.WriteLine("\n========== DANH SÁCH SINH VIÊN ==========");

    foreach (var student in students)
    {
        Console.WriteLine(
            $"Mã sinh viên: {student.StudentCode} | Họ tên: {student.FullName}");
    }

    Console.WriteLine("\n========== KẾT THÚC KIỂM TRA ==========\n");
}

// 4. Cấu hình HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
