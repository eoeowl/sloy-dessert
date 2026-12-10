using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Sloy.Data;
using Sloy.Models;
namespace Sloy.Controllers;

public class AccountController(Store db) : Controller
{
    async Task SignIn(Customer c) => await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, c.Id.ToString()), new Claim(ClaimTypes.Name, c.Name), new Claim(ClaimTypes.Email, c.Email), new Claim(ClaimTypes.Role, c.Role) }, CookieAuthenticationDefaults.AuthenticationScheme)));
    IActionResult After(string? url, Customer c) => !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? LocalRedirect(url) : c.Role == "Admin" ? RedirectToAction("Index", "Admin") : RedirectToAction("Index", "Orders");
    [HttpGet] public IActionResult Login(string? returnUrl) => View(new LoginForm { ReturnUrl = returnUrl });
    [HttpPost, EnableRateLimiting("auth")] public async Task<IActionResult> Login(LoginForm f) { if (!ModelState.IsValid) return View(f); var c = db.UserByEmail(f.Email); if (c == null || !db.PasswordMatches(c, f.Password)) { ModelState.AddModelError("", "Неверная почта или пароль"); return View(f); } await SignIn(c); return After(f.ReturnUrl, c); }
    [HttpGet] public IActionResult Register(string? returnUrl) => View(new RegisterForm { ReturnUrl = returnUrl });
    [HttpPost, EnableRateLimiting("auth")] public async Task<IActionResult> Register(RegisterForm f) { if (!ModelState.IsValid) return View(f); try { var id = db.AddUser(f.Name, f.Email, f.Phone, f.Password); var c = db.User(id)!; await SignIn(c); return After(f.ReturnUrl, c); } catch (SqliteException ex) when (ex.SqliteErrorCode == 19) { ModelState.AddModelError("Email", "Этот адрес уже зарегистрирован"); return View(f); } }
    [Authorize, HttpPost] public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); return RedirectToAction("Index", "Catalog"); }
    [Authorize, HttpGet] public IActionResult Profile() { var c = db.User(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)); return c == null ? NotFound() : View(new ProfileForm { Name = c.Name, Phone = c.Phone }); }
    [Authorize, HttpPost] public async Task<IActionResult> Profile(ProfileForm f) { if (!ModelState.IsValid) return View(f); var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!); db.UpdateProfile(id, f); await SignIn(db.User(id)!); TempData["Success"] = "Профиль обновлён"; return RedirectToAction(nameof(Profile)); }
}
