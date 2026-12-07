using AllInOne.Models;
using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Security.Cryptography;

namespace AllInOne.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly VisitorService _visitorService;
    private readonly TokenService _tokenService;
    private readonly EmailService _emailService;
    private readonly IDataProtector _otpProtector;

    public AccountController(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        VisitorService visitorService,
        TokenService tokenService,
        EmailService emailService,
        IDataProtectionProvider dataProtectionProvider)
    {
        _users = users;
        _signIn = signIn;
        _visitorService = visitorService;
        _tokenService = tokenService;
        _emailService = emailService;
        _otpProtector = dataProtectionProvider.CreateProtector("OTP-Code");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (!string.IsNullOrEmpty(returnUrl) && !Url.IsLocalUrl(returnUrl))
            returnUrl = "/";
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _users.FindByEmailAsync(vm.Email);
        if (user == null)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(vm);
        }

        var result = await _signIn.CheckPasswordSignInAsync(user, vm.Password, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            var currentIp = GetClientIp();
            var claims = await _users.GetClaimsAsync(user);

            var ipClaim = claims.FirstOrDefault(c => c.Type == "LoginIp");
            if (ipClaim != null && ipClaim.Value != currentIp)
            {
                await _users.RemoveClaimAsync(user, ipClaim);
                await _users.AddClaimAsync(user, new Claim("LoginIp", currentIp));
            }
            else if (ipClaim == null)
            {
                await _users.AddClaimAsync(user, new Claim("LoginIp", currentIp));
            }

            if (!string.IsNullOrEmpty(user.DisplayName) && !claims.Any(c => c.Type == "DisplayName"))
            {
                await _users.AddClaimAsync(user, new Claim("DisplayName", user.DisplayName));
            }

            await _signIn.SignInAsync(user, isPersistent: true);

            try
            {
                var ua = Request.Headers["User-Agent"].ToString();
                await _visitorService.LogLoginEventAsync(currentIp, ua, vm.Email);
            }
            catch { }

            return RedirectToLocal(vm.ReturnUrl);
        }

        if (result.IsLockedOut)
            ModelState.AddModelError("", "Account locked due to multiple failed attempts.");
        else
            ModelState.AddModelError("", "Invalid email or password.");

        return View(vm);
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = new ApplicationUser
        {
            UserName = vm.Email,
            Email = vm.Email,
            DisplayName = vm.DisplayName,
            EmailConfirmed = true
        };

        var result = await _users.CreateAsync(user, vm.Password);

        if (result.Succeeded)
        {
            var currentIp = GetClientIp();

            await _users.AddClaimAsync(user, new Claim("LoginIp", currentIp));
            await _users.AddClaimAsync(user, new Claim("DisplayName", user.DisplayName ?? vm.Email));

            await _signIn.SignInAsync(user, isPersistent: true);

            try
            {
                await _emailService.SendWelcomeEmailAsync(user.Email!, user.DisplayName ?? vm.Email);
            }
            catch { }

            try
            {
                var ua = Request.Headers["User-Agent"].ToString();
                await _visitorService.LogLoginEventAsync(currentIp, ua, vm.Email);
            }
            catch { }

            return RedirectToAction("Index", "Home");
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ExternalLogin(string provider = "Google", string? returnUrl = null)
    {
        // Relative redirectUrl ensures scheme/host always match the active request pipeline
        var redirectUrl = Url.Action(nameof(ExternalCallback), "Account", new { returnUrl });
        var properties = _signIn.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [HttpGet]
    public async Task<IActionResult> ExternalCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (!string.IsNullOrEmpty(remoteError))
        {
            ModelState.AddModelError("", $"Error from Google: {remoteError}");
            return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
        }

        var info = await _signIn.GetExternalLoginInfoAsync();
        if (info == null)
        {
            ModelState.AddModelError("", "Unable to load Google login information. Please ensure cookies are enabled and try again.");
            return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError("", "Google did not return an email address.");
            return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
        }

        var user = await _users.FindByEmailAsync(email);
        bool isNewUser = false;

        if (user == null)
        {
            isNewUser = true;
            var displayName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email.Split('@')[0];
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName
            };

            var createResult = await _users.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                ModelState.AddModelError("", string.Join(" ", createResult.Errors.Select(e => e.Description)));
                return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
            }
        }

        var existingLogins = await _users.GetLoginsAsync(user);
        if (!existingLogins.Any(l => l.LoginProvider == info.LoginProvider && l.ProviderKey == info.ProviderKey))
        {
            await _users.AddLoginAsync(user, info);
        }

        var currentIp = GetClientIp();
        var userClaims = await _users.GetClaimsAsync(user);

        if (!userClaims.Any(c => c.Type == "LoginIp"))
            await _users.AddClaimAsync(user, new Claim("LoginIp", currentIp));
        if (!userClaims.Any(c => c.Type == "DisplayName"))
            await _users.AddClaimAsync(user, new Claim("DisplayName", user.DisplayName ?? email));

        // Sign in with persistent cookie and clear temporary external cookie
        await _signIn.SignInAsync(user, isPersistent: true);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        if (isNewUser)
        {
            try
            {
                await _emailService.SendWelcomeEmailAsync(user.Email!, user.DisplayName ?? email);
            }
            catch { }
        }

        try
        {
            var ua = Request.Headers["User-Agent"].ToString();
            await _visitorService.LogLoginEventAsync(currentIp, ua, email);
        }
        catch { }

        return RedirectToLocal(returnUrl);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        Response.Cookies.Delete("X-Access-Token");
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // ==========================================
    // USER PROFILE
    // ==========================================
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.GetUserAsync(User);
        if (user == null) return RedirectToAction(nameof(Login));

        var model = new ProfileViewModel
        {
            DisplayName = user.DisplayName ?? user.UserName ?? "User",
            Email = user.Email ?? "",
            Initial = (user.DisplayName ?? user.Email ?? "U").Substring(0, 1).ToUpper()
        };

        return View(model);
    }

    // ==========================================
    // FORGOT PASSWORD & SECURE 6-DIGIT OTP
    // ==========================================

    [HttpGet]
    public IActionResult ForgotPassword() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _users.FindByEmailAsync(vm.Email);

        if (user == null)
        {
            ModelState.AddModelError("Email", "This email address is not registered in our system.");
            return View(vm);
        }

        int otpNumber = RandomNumberGenerator.GetInt32(100000, 1000000);
        string otp = otpNumber.ToString();

        var protectedOtp = _otpProtector.Protect($"{user.Id}:{otp}");

        Response.Cookies.Append("PwdResetOtp", protectedOtp, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = DateTime.UtcNow.AddMinutes(15)
        });

        await _emailService.SendOtpEmailAsync(user.Email!, otp);

        return RedirectToAction(nameof(VerifyOtp), new { email = vm.Email });
    }

    [HttpGet]
    public IActionResult VerifyOtp(string email)
    {
        return View(new ResetPasswordViewModel { Email = email });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(ResetPasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _users.FindByEmailAsync(vm.Email);
        if (user == null) return View(vm);

        var protectedOtp = Request.Cookies["PwdResetOtp"];
        if (string.IsNullOrEmpty(protectedOtp))
        {
            ModelState.AddModelError("", "OTP expired or invalid. Please try again.");
            return View(vm);
        }

        try
        {
            var decoded = _otpProtector.Unprotect(protectedOtp);
            var parts = decoded.Split(':');

            if (parts[0] != user.Id || parts[1] != vm.OtpCode)
            {
                ModelState.AddModelError("", "Invalid OTP code.");
                return View(vm);
            }
        }
        catch
        {
            ModelState.AddModelError("", "OTP expired or invalid.");
            return View(vm);
        }

        var removeResult = await _users.RemovePasswordAsync(user);
        if (removeResult.Succeeded)
        {
            var addResult = await _users.AddPasswordAsync(user, vm.NewPassword);
            if (addResult.Succeeded)
            {
                Response.Cookies.Delete("PwdResetOtp");

                try
                {
                    await _emailService.SendPasswordChangedEmailAsync(user.Email!, user.DisplayName ?? "User");
                }
                catch { }

                TempData["Success"] = "Password changed successfully! You can now login.";
                return RedirectToAction(nameof(Login));
            }
            foreach (var error in addResult.Errors) ModelState.AddModelError("", error.Description);
        }
        else
        {
            foreach (var error in removeResult.Errors) ModelState.AddModelError("", error.Description);
        }

        return View(vm);
    }

    private string GetClientIp()
    {
        var forwarded = Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
            return forwarded.Split(',')[0].Trim();

        return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl!);

        return RedirectToAction("Index", "Home");
    }
}