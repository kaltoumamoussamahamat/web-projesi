using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.ViewModels;
using VetClinicApp.Security;

namespace VetClinicApp.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            PhoneNumber = model.PhoneNumber?.Trim(),
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, RoleNames.Uye);
        await _signInManager.SignInAsync(user, isPersistent: false);

        TempData["Success"] = "Kayıt işleminiz başarıyla tamamlandı. Hoş geldiniz!";
        return RedirectToAction("Index", "Pets");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _signInManager.PasswordSignInAsync(
            model.Email.Trim(),
            model.Password,
            model.RememberMe,
            lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "E-posta adresi veya şifre hatalı.");
            return View(model);
        }

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user != null && await _userManager.IsInRoleAsync(user, RoleNames.Admin))
            return RedirectToAction("Index", "Admin");

        return RedirectToAction("Index", "Appointments");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        TempData["Success"] = "Başarıyla çıkış yaptınız.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return NotFound();

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var baseUrl = $"{Request.Scheme}://{Request.Host}";

        var vm = new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            Roles = roles,
            McpApiKeyPrefix = user.McpApiKeyPrefix,
            NewlyGeneratedMcpApiKey = TempData["NewMcpApiKey"] as string,
            McpEndpointUrl = $"{baseUrl}/mcp"
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return NotFound();

        if (!ModelState.IsValid)
        {
            model.Email = user.Email ?? string.Empty;
            model.Roles = (await _userManager.GetRolesAsync(user)).ToList();
            model.McpApiKeyPrefix = user.McpApiKeyPrefix;
            model.McpEndpointUrl = $"{Request.Scheme}://{Request.Host}/mcp";
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = model.PhoneNumber?.Trim();
        await _userManager.UpdateAsync(user);

        TempData["Success"] = "Profil bilgileriniz güncellendi.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> GenerateMcpKey()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return NotFound();

        var rawKey = McpApiKeyHelper.GenerateRawKey();
        user.McpApiKeyHash = McpApiKeyHelper.HashKey(rawKey);
        user.McpApiKeyPrefix = McpApiKeyHelper.GetPrefix(rawKey);
        await _userManager.UpdateAsync(user);

        TempData["NewMcpApiKey"] = rawKey;
        TempData["Success"] = "Yeni MCP API anahtarınız oluşturuldu. Güvenlik nedeniyle yalnızca bu ekranda bir kez gösterilir.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
