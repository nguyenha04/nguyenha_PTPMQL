
using System.Text;
using System.Text.Encodings.Web;
using DemoMVC.Models.Entities;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace DemoMVC.Controllers
{
    public class AccountController : Controller
    {
        private const string EmailActionNotice =
            "Nếu địa chỉ email hợp lệ, thư sẽ được gửi. Nếu chưa nhận được email, hãy thử lại sau hoặc liên hệ quản trị viên.";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailSender emailSender,
            ILogger<AccountController> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _emailSender = emailSender;
            _logger = logger;
        }

        // =========================
        // ĐĂNG KÝ - GET
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        // =========================
        // ĐĂNG KÝ - POST
        // =========================
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = model.FullName.Trim(),
                EmailConfirmed = false
            };

            var result = await _userManager.CreateAsync(
                user, model.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty, error.Description);
                }

                return View(model);
            }

            var userRoleResult = await _userManager.AddToRoleAsync(user, "User");
            if (!userRoleResult.Succeeded)
            {
                var errors = string.Join(
                    "; ",
                    userRoleResult.Errors.Select(error => error.Description));
                _logger.LogError(
                    "Không thể gán role User cho tài khoản mới {Email}: {Errors}",
                    email,
                    errors);
                throw new InvalidOperationException(
                    "Không thể gán quyền User cho tài khoản mới.");
            }

            var confirmationLink = await CreateEmailConfirmationLinkAsync(user);
            var emailContent = CreateConfirmationEmailContent(
                user.FullName,
                confirmationLink);

            try
            {
                await _emailSender.SendEmailAsync(
                    email,
                    "Xác nhận tài khoản DemoMVC",
                    emailContent);

                return View("RegisterConfirmation");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không gửi được email xác nhận cho tài khoản {Email}",
                    email);

                TempData["EmailErrorMessage"] =
                    "Tài khoản đã được tạo nhưng chưa gửi được email xác nhận. " +
                    "Bạn có thể thử gửi lại liên kết hoặc liên hệ quản trị viên.";

                return View("RegisterConfirmation");
            }
        }

        // =========================
        // XÁC NHẬN EMAIL - GET
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(
            string userId,
            string code)
        {
            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(code))
            {
                return View("ConfirmEmail", false);
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
                return View("ConfirmEmail", false);

            if (user.EmailConfirmed)
                return View("ConfirmEmail", true);

            try
            {
                // Giải mã token
                var decodedToken = Encoding.UTF8.GetString(
                    WebEncoders.Base64UrlDecode(code));

                // Xác nhận email
                var result = await _userManager.ConfirmEmailAsync(
                    user,
                    decodedToken);

                return View("ConfirmEmail", result.Succeeded);
            }
            catch (FormatException)
            {
                return View("ConfirmEmail", false);
            }
        }

        // =========================
        // GỬI LẠI EMAIL XÁC NHẬN - GET
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public IActionResult ResendConfirmationEmail()
        {
            return View(new ResendConfirmationVM());
        }

        // =========================
        // GỬI LẠI EMAIL XÁC NHẬN - POST
        // =========================
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendConfirmationEmail(
            ResendConfirmationVM model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);

            if (user is not null && !user.EmailConfirmed)
            {
                var confirmationLink = await CreateEmailConfirmationLinkAsync(user);
                var emailContent = CreateConfirmationEmailContent(
                    user.FullName,
                    confirmationLink);

                try
                {
                    await _emailSender.SendEmailAsync(
                        email,
                        "Xác nhận tài khoản DemoMVC",
                        emailContent);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Không gửi được email xác nhận cho tài khoản {Email}",
                        email);
                }
            }

            TempData["EmailNotice"] = EmailActionNotice;
            return View("ResendConfirmationConfirmation");
        }

        // =========================
        // ĐĂNG NHẬP - GET
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // =========================
        // ĐĂNG NHẬP - POST
        // =========================
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            LoginVM model,
            string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();

            var user = await _userManager.FindByEmailAsync(email);

            if (user == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Email hoặc mật khẩu không chính xác.");

                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (!string.IsNullOrEmpty(returnUrl) &&
                    Url.IsLocalUrl(returnUrl))
                {
                    return LocalRedirect(returnUrl);
                }

                return RedirectToAction("Index", "Home");
            }

            if (result.IsNotAllowed)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Email chưa được xác nhận. " +
                    "Vui lòng kiểm tra hộp thư của bạn.");

                return View(model);
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản đã bị khóa do đăng nhập sai nhiều lần.");

                return View(model);
            }

            ModelState.AddModelError(
                string.Empty,
                "Email hoặc mật khẩu không chính xác.");

            return View(model);
        }

        // =========================
        // ĐĂNG XUẤT - POST
        // =========================
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();

            return RedirectToAction("Index", "Home");
        }

        // =========================
        // TỪ CHỐI TRUY CẬP
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // =========================
        // QUÊN MẬT KHẨU - GET
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        // =========================
        // QUÊN MẬT KHẨU - POST
        // =========================
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordVM model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);
            if (user is null || !await _userManager.IsEmailConfirmedAsync(user))
            {
                TempData["EmailNotice"] = EmailActionNotice;
                return View("ForgotPasswordConfirmation");
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var resetLink = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { email = user.Email, code = encodedToken },
                protocol: Request.Scheme);

            if (string.IsNullOrEmpty(resetLink))
            {
                throw new InvalidOperationException("Không tạo được liên kết đặt lại mật khẩu.");
            }

            var safeLink = HtmlEncoder.Default.Encode(resetLink);
            var emailContent = $"""
                <h2>Đặt lại mật khẩu DemoMVC</h2>
                <p>Nhấn vào liên kết bên dưới để đặt mật khẩu mới:</p>
                <p><a href="{safeLink}">ĐẶT LẠI MẬT KHẨU</a></p>
                <p>Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này.</p>
                """;

            try
            {
                await _emailSender.SendEmailAsync(
                    user.Email!,
                    "Đặt lại mật khẩu DemoMVC",
                    emailContent);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không gửi được email đặt lại mật khẩu cho tài khoản {Email}",
                    email);
            }

            TempData["EmailNotice"] = EmailActionNotice;
            return View("ForgotPasswordConfirmation");
        }

        // =========================
        // ĐẶT LẠI MẬT KHẨU - GET
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public IActionResult ResetPassword(string? email = null, string? code = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return BadRequest("Liên kết đặt lại mật khẩu không hợp lệ.");
            }

            return View(new ResetPasswordVM
            {
                Email = email ?? string.Empty,
                Code = code
            });
        }

        // =========================
        // ĐẶT LẠI MẬT KHẨU - POST
        // =========================
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordVM model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ.");
                return View(model);
            }

            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(
                    WebEncoders.Base64UrlDecode(model.Code));
            }
            catch (FormatException)
            {
                ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ.");
                return View(model);
            }

            var result = await _userManager.ResetPasswordAsync(
                user,
                decodedToken,
                model.Password);

            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Mật khẩu đã được đặt lại. Vui lòng đăng nhập.";
                return RedirectToAction(nameof(Login));
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        private async Task<string> CreateEmailConfirmationLinkAsync(
            ApplicationUser user)
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(
                Encoding.UTF8.GetBytes(token));
            var confirmationLink = Url.Action(
                nameof(ConfirmEmail),
                "Account",
                new
                {
                    userId = user.Id,
                    code = encodedToken
                },
                protocol: Request.Scheme);

            return confirmationLink
                ?? throw new InvalidOperationException(
                    "Không tạo được liên kết xác nhận email.");
        }

        private static string CreateConfirmationEmailContent(
            string fullName,
            string confirmationLink)
        {
            var safeName = HtmlEncoder.Default.Encode(fullName);
            var safeLink = HtmlEncoder.Default.Encode(confirmationLink);

            return $"""
                <h2>Xin chào {safeName}!</h2>
                <p>Cảm ơn bạn đã đăng ký tài khoản DemoMVC.</p>
                <p>Vui lòng nhấn vào liên kết bên dưới để xác nhận email:</p>
                <p><a href="{safeLink}">XÁC NHẬN EMAIL</a></p>
                <p>Nếu bạn không thực hiện đăng ký, vui lòng bỏ qua email này.</p>
                <p>Trân trọng,<br/>DemoMVC</p>
                """;
        }
    }
}
