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

## Bài 14: Quản lý Role và phân quyền động

- Admin quản lý Role tại `/Roles`, gán nhiều Role cho user tại `/UserRoles`, và cấu hình ma trận controller/action/HTTP method tại `/RolePermissions`.
- Bộ lọc toàn cục kiểm tra quyền theo role trên mỗi request; nếu user có ít nhất một role được cấp quyền thì action được phép. Action chưa có quyền sẽ bị chặn.
- Các action Account có `[AllowAnonymous]`, cùng Home/Lesson/Lesson5 được khai báo công khai rõ ràng. Role `Admin` và `User` không thể xóa; Role Admin luôn giữ quyền quản trị để tránh tự khóa.
- Migration `AddRolePermissionsAndSeedState` bổ sung bảng `RolePermissions` và `PermissionSeedStates`. Hãy sao lưu database rồi áp dụng migration vào đúng database đã chọn trước khi chạy ứng dụng phiên bản này:

  ```powershell
  dotnet ef database update
  ```

- Ứng dụng không tự chạy migration. Lệnh trên không được chạy nhắm vào database production nếu chưa có kế hoạch sao lưu/khôi phục phù hợp.

## Bài 15: Nhập dữ liệu Excel/CSV

- Admin truy cập **Nhập dữ liệu** trên thanh điều hướng để chọn một bảng, tải file mẫu CSV hoặc xem trước file `.xlsx`/`.csv`.
- Các bảng nhập được lấy từ danh sách cho phép: `Students`, `Faculties`, `RolePermissions`, `PermissionSeedStates`. Không có bảng Identity (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, ...) trong danh sách hoặc API ghi.
- File phải có đúng các cột trong mẫu; tối đa 10 MB và 5.000 dòng. Mã sinh viên có thể để trống để hệ thống tự sinh theo quy tắc hiện tại. Vai trò, Action, khóa ngoại và dữ liệu trùng được kiểm tra trước khi ghi.
- Sau bước xem trước, chọn **Ghi bổ sung** hoặc **Ghi đè dữ liệu**. Ghi đè chỉ tác động đến bảng đã chọn và được thực hiện trong transaction; thao tác bị từ chối nếu làm mất khoa đang được sinh viên tham chiếu hoặc các quyền quản trị bắt buộc của Admin. Bản xem trước chỉ dùng một lần, gắn với người đăng nhập và hết hạn sau 15 phút.
- Không cần migration mới. Không chạy chức năng nhập trên dữ liệu production nếu chưa sao lưu và có phương án phục hồi phù hợp.
