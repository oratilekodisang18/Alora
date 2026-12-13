using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Alora.Helpers;
using Alora.Models;
using Alora.ViewModels;

namespace Alora.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _users;

    public AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users)
    {
        _signIn = signIn;
        _users = users;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginForm());
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginForm form, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(form);

        var user = await _users.FindByEmailAsync(form.Email);
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await _signIn.PasswordSignInAsync(user, form.Password, form.RememberMe, lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            // Same message whether the email or the password was wrong, so nobody can probe for accounts.
            ModelState.AddModelError(string.Empty, result.IsLockedOut
                ? "Too many attempts. Try again in a few minutes."
                : "That email and password don't match.");
            return View(form);
        }

        return await LandAsync(user!, returnUrl);
    }

    // Self-registration creates Buyers only. Agent and Occupant accounts are never self-assigned.
    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new RegisterForm());
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterForm form, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(form);

        var user = new ApplicationUser
        {
            UserName = form.Email.Trim(), Email = form.Email.Trim(),
            DisplayName = form.DisplayName.Trim()
        };
        var result = await _users.CreateAsync(user, form.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(form);
        }

        await _users.AddToRoleAsync(user, Roles.Buyer);
        await _signIn.SignInAsync(user, isPersistent: false);
        return await LandAsync(user, returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Denied() => View();

    private async Task<IActionResult> LandAsync(ApplicationUser user, string? returnUrl)
    {
        // Url.IsLocalUrl stops "open redirect" attacks (a login link that bounces you to another site).
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);

        var roles = await _users.GetRolesAsync(user);
        var (action, controller) = RoleRouting.HomeFor(roles.Contains);
        return RedirectToAction(action, controller);
    }
}
