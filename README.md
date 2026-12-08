Routing trong .NET MVC
- Route là cơ chế ánh xạ Url hoặc có thể nói Route chịu trách nhiệm điều hướng đến trang tương ứng với Url được nhập
- cấu tạo của Route trong .NET MVC "{controller=Home}/{action=Index}/{id?}" trong đó:
    + Home là giá trị nhập vào tương ứng với tên của controller bỏ hậu tố controller
    + Index là tên method public
    + id là tham số
- có 2 cách để cấu tạo Route trong .NET MVC
    + cách 1: dùng Route gắn trên controller/action (Convention-based Routing)
    ```
        [Route("orders")]
        public class OrderController : Controller
        {
            [HttpGet("")]
            public IActionResult Index() { }

            [HttpGet("create")]
            public IActionResult Create() { }

            [HttpGet("edit/{id}")]
            public IActionResult Edit(int id) { }
        }
    ```
    + cách 2: dùng Convention-based Routing (mặc định trong Program.cs)
    ```
        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}");
    ```      

## Cấu hình xác thực và email khi chạy local

Các migration Identity hiện có cần được áp dụng vào `DemoDb.db` trước lần chạy đầu tiên sau khi bật seed. Không tự động cập nhật Database khi khởi động; hãy sao lưu và xác nhận trước khi chạy lệnh cập nhật migration.

Thông tin tài khoản Admin mặc định và SMTP không được lưu dưới dạng giá trị thật trong `appsettings.json`. Với `UserSecretsId` đã khai báo trong project, đặt cấu hình local từ thư mục chứa `.csproj`:

```powershell
dotnet user-secrets set "SeedAdmin:Email" "admin@example.com"
dotnet user-secrets set "SeedAdmin:Password" "<mật khẩu mạnh do bạn tự chọn>"
dotnet user-secrets set "EmailSettings:Host" "smtp.gmail.com"
dotnet user-secrets set "EmailSettings:Port" "587"
dotnet user-secrets set "EmailSettings:Email" "<địa chỉ Gmail gửi thư>"
dotnet user-secrets set "EmailSettings:Password" "<Gmail App Password>"
```

`UserSecretsId` đã có sẵn trong `DemoMVC.csproj`, vì vậy không cần chạy `dotnet user-secrets init`. Hãy tạo Gmail App Password trong cấu hình bảo mật tài khoản Google; không dùng mật khẩu đăng nhập Gmail thông thường.

Tài khoản Admin chỉ được tạo khi chưa có user với email đã cấu hình; password cấu hình không thay đổi password của tài khoản đã tồn tại. Người đăng ký mới nhận role `User`; role này có quyền đọc Student/Faculty, còn thao tác ghi dành cho Admin.
