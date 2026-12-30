using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserListApp.Models;
using UserListApp.Services;

namespace UserListApp.Controllers;

[AllowAnonymous]
public class AccountController(Users users, ConfirmationMail mail) : Controller
{
    [HttpGet("/login")]
    public IActionResult Login(string? status)
    {
        if (User.Identity!.IsAuthenticated)
            return Redirect("/");

        if (status == "revoked" || HttpContext.Items.ContainsKey("revoked"))
            TempData["Error"] = "Your account was blocked or deleted. You’ve been signed out.";

        return View("Account", new AccountViewModel());
    }

    [HttpPost("/login")]
    public async Task<IActionResult> Login([FromForm] AccountViewModel model)
    {
        if (User.Identity!.IsAuthenticated)
            return Redirect("/");

        if (!ModelState.IsValid)
            return View("Account", model);

        var (id, blocked) = await users.Login(model.Email.Trim(), model.Password);
        if (blocked || id is null)
        {
            ModelState.AddModelError("", blocked ? "Your account is blocked." : "Incorrect email or password.");

            return View("Account", model);
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, id.Value.ToString())],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));

        return Redirect("/");
    }

    [HttpGet("/register")]
    public IActionResult Register()
    {
        if (User.Identity!.IsAuthenticated)
            return Redirect("/");

        return View("Account", new AccountViewModel { Registering = true });
    }

    [HttpPost("/register")]
    public async Task<IActionResult> Register([FromForm] AccountViewModel model)
    {
        if (User.Identity!.IsAuthenticated)
            return Redirect("/");

        model.Registering = true;
        var name = model.FullName?.Trim() ?? "";
        if (name.Length is 0 or > 100)
            ModelState.AddModelError(nameof(model.FullName), "Enter your name using up to 100 characters.");

        if (!ModelState.IsValid)
            return View("Account", model);

        var email = model.Email.Trim();
        var account = await users.Register(name, email, model.Password);
        if (account is null)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");

            return View("Account", model);
        }

        if (await mail.Send(account.Value, email))
            TempData["Success"] = "Account created. Check your inbox to verify your email. You can sign in now.";
        else
            TempData["Error"] = "Account created, but the confirmation email couldn’t be sent. Sign in to retry.";

        return RedirectToAction(nameof(Login));
    }

    [HttpGet("/register/confirm")]
    public async Task<IActionResult> Confirm(string? token)
    {
        var verified = false;
        if (!string.IsNullOrEmpty(token))
        {
            try
            {
                verified = await users.Verify(mail.ReadToken(token));
            }
            catch (CryptographicException)
            {
                verified = false;
            }
        }
        TempData[verified ? "Success" : "Error"] = verified
            ? "Your email is verified."
            : "This confirmation link is invalid or expired. Sign in to request a new one.";

        return Redirect(User.Identity!.IsAuthenticated ? "/" : "/login");
    }
}
