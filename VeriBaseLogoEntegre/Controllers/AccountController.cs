using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Controllers
{
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private readonly IUserService _userService;
        private readonly ILogService _logService;
        private static readonly Dictionary<string, (int Attempts, DateTime LockedUntil)> _loginAttempts = new();
        private static readonly object _lockObj = new();

        public AccountController(IUserService userService, ILogService logService)
        {
            _userService = userService;
            _logService = logService;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string username, string password, string? returnUrl = null)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Kullanıcı adı ve şifre zorunludur.";
                ViewBag.ReturnUrl = returnUrl;
                return View();
            }
            string key = username.Trim().ToLowerInvariant();
            lock (_lockObj)
            {
                if (_loginAttempts.TryGetValue(key, out var info) && info.LockedUntil > DateTime.Now)
                {
                    double remaining = (info.LockedUntil - DateTime.Now).TotalMinutes;
                    ViewBag.Error = $"Çok fazla hatalı deneme. {Math.Ceiling(remaining)} dakika sonra tekrar deneyin.";
                    ViewBag.ReturnUrl = returnUrl;
                    return View();
                }
            }
            bool valid = await _userService.ValidateCredentialsAsync(username.Trim(), password);
            lock (_lockObj)
            {
                if (!valid)
                {
                    (int Attempts, DateTime LockedUntil) info = _loginAttempts.TryGetValue(key, out var existing)
                        ? existing
                        : (0, DateTime.MinValue);
                    int attempts = info.Attempts + 1;
                    DateTime lockedUntil = attempts >= 5 ? DateTime.Now.AddMinutes(5) : DateTime.MinValue;
                    _loginAttempts[key] = (attempts, lockedUntil);
                }
                else
                    _loginAttempts.Remove(key);
            }
            if (!valid)
            {
                ViewBag.Error = "Kullanıcı adı veya şifre hatalı.";
                ViewBag.ReturnUrl = returnUrl;
                return View();
            }
            List<Claim> claims = new List<Claim> { new Claim(ClaimTypes.Name, username.Trim()) };
            ClaimsIdentity identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            ClaimsPrincipal principal = new ClaimsPrincipal(identity);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
                new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) });
            await _logService.LogSuccessAsync(nameof(AccountController), $"Kullanıcı giriş yaptı: {username}");
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Settings");
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            string? username = User.Identity?.Name;
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await _logService.LogInfoAsync(nameof(AccountController), $"Kullanıcı çıkış yaptı: {username}");
            return RedirectToAction("Login");
        }
    }
}