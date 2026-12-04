using AllInOne.Models;
using AllInOne.ViewModels;
using AllInOne.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

namespace AllInOne.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly VisitorService _visitorService;
    private readonly TokenService _tokenService;
    private readonly EmailService _emailService;

    public AccountController(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        VisitorService visitorService,
        TokenService tokenService,
        EmailService emailService)
    {
        _users = users;
        _signIn = signIn;
        _visitorService = visitorService;
        _tokenService = tokenService;
        _emailService = emailService;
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
            var currentIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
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

            await _signIn.SignInAsync(user, isPersistent: false);

            // NOTICE: The Welcome Email is removed from here.
            // Normal logins do not send the Welcome Email anymore.

            var ua = Request.Headers["User-Agent"].ToString();
            await _visitorService.LogLoginEventAsync(currentIp, ua, vm.Email);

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
            var currentIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            await _users.AddClaimAsync(user, new Claim("LoginIp", currentIp));
            await _users.AddClaimAsync(user, new Claim("DisplayName", user.DisplayName ?? vm.Email));

            await _signIn.SignInAsync(user, isPersistent: false);

            // 1. WELCOME EMAIL (Manual Registration) - SENT HERE
            await _emailService.SendWelcomeEmailAsync(user.Email!, user.DisplayName!);

            var ua = Request.Headers["User-Agent"].ToString();
            await _visitorService.LogLoginEventAsync(currentIp, ua, vm.Email);

            return RedirectToAction("Index", "Home");
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ExternalLogin(string provider = "Google", string? returnUrl = null)
    {
        var redirectUrl = Url.Action(nameof(ExternalCallback), "Account", new { returnUrl }, Request.Scheme)!;
        var properties = _signIn.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [HttpGet]
    public async Task<IActionResult> ExternalCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (remoteError != null)
        {
            ModelState.AddModelError("", $"Error from Google: {remoteError}");
            return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
        }

        var info = await _signIn.GetExternalLoginInfoAsync();
        if (info == null) return RedirectToAction(nameof(Login));

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError("", "Google did not return an email address.");
            return View("Login", new LoginViewModel { ReturnUrl = returnUrl });
        }

        var user = await _users.FindByEmailAsync(email);

        // 2. WELCOME EMAIL (Google Registration) - SENT HERE ONLY IF USER IS NULL
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email
            };
            await _users.CreateAsync(user);
            await _users.AddLoginAsync(user, info);

            // Send Welcome Email ONLY on first-time Google registration
            await _emailService.SendWelcomeEmailAsync(user.Email!, user.DisplayName!);
        }

        var currentIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
        var userClaims = await _users.GetClaimsAsync(user);

        if (!userClaims.Any(c => c.Type == "LoginIp"))
            await _users.AddClaimAsync(user, new Claim("LoginIp", currentIp));
        if (!userClaims.Any(c => c.Type == "DisplayName"))
            await _users.AddClaimAsync(user, new Claim("DisplayName", user.DisplayName ?? email));

        await _signIn.SignInAsync(user, isPersistent: false);

        var ua = Request.Headers["User-Agent"].ToString();
        await _visitorService.LogLoginEventAsync(currentIp, ua, email);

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

        var dataProtectionProvider = DataProtectionProvider.Create("AllInOne");
        var protector = dataProtectionProvider.CreateProtector("OTP-Code");
        var protectedOtp = protector.Protect($"{user.Id}:{otp}");

        Response.Cookies.Append("PwdResetOtp", protectedOtp, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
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

        var dataProtectionProvider = DataProtectionProvider.Create("AllInOne");
        var protector = dataProtectionProvider.CreateProtector("OTP-Code");

        try
        {
            var decoded = protector.Unprotect(protectedOtp);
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

        // OTP is valid, reset the password
        var removeResult = await _users.RemovePasswordAsync(user);
        if (removeResult.Succeeded)
        {
            var addResult = await _users.AddPasswordAsync(user, vm.NewPassword);
            if (addResult.Succeeded)
            {
                Response.Cookies.Delete("PwdResetOtp");

                // 3. PASSWORD CHANGED EMAIL - SENT HERE
                await _emailService.SendPasswordChangedEmailAsync(user.Email!, user.DisplayName ?? "User");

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

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl!);

        return RedirectToAction("Index", "Home");
    }
}