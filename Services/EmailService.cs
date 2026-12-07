using System.Net;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Utils;

namespace AllInOne.Services;

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    private const string SiteBaseUrl = "https://allinoneimagetools.runasp.net";

    public EmailService(IConfiguration config, IWebHostEnvironment env)
    {
        _config = config;
        _env = env;
    }

    public async Task SendEmailAsync(string toEmail, string subject, string htmlMessage)
    {
        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(
            _config["EmailSettings:FromName"] ?? "ALL In One Team",
            _config["EmailSettings:FromEmail"] ?? "noreply@allinone.com"));
        email.To.Add(MailboxAddress.Parse(toEmail));
        email.Subject = subject;

        var builder = new BodyBuilder();

        // Embed wwwroot/images/logo1.png inline via Content-ID so Gmail & Outlook display it reliably
        string logoPath = Path.Combine(_env.WebRootPath, "images", "logo1.png");
        string logoSrc;
        if (File.Exists(logoPath))
        {
            var logoResource = await builder.LinkedResources.AddAsync(logoPath);
            logoResource.ContentId = MimeUtils.GenerateMessageId();
            logoSrc = $"cid:{logoResource.ContentId}";
        }
        else
        {
            logoSrc = $"{SiteBaseUrl}/images/logo1.png";
        }

        builder.HtmlBody = htmlMessage.Replace("{{LOGO_SRC}}", logoSrc, StringComparison.Ordinal);
        email.Body = builder.ToMessageBody();

        using var smtp = new SmtpClient();
        if (int.TryParse(_config["EmailSettings:Timeout"], out int timeoutMs) && timeoutMs > 0)
        {
            smtp.Timeout = timeoutMs;
        }

        try
        {
            await smtp.ConnectAsync(
                _config["EmailSettings:SmtpServer"] ?? "smtp.gmail.com",
                int.Parse(_config["EmailSettings:SmtpPort"] ?? "587"),
                SecureSocketOptions.StartTls);

            await smtp.AuthenticateAsync(
                _config["EmailSettings:SmtpUsername"],
                _config["EmailSettings:SmtpPassword"]);

            await smtp.SendAsync(email);
        }
        finally
        {
            if (smtp.IsConnected)
            {
                await smtp.DisconnectAsync(true);
            }
        }
    }

    // Sent when a user FIRST creates an account
    public async Task SendWelcomeEmailAsync(string toEmail, string displayName)
    {
        string safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(displayName) ? "there" : displayName);
        string subject = "Welcome to ALL In One — Images & Doc Tools";

        string innerContent = $@"
            <div style='display:inline-block; background:#f5f3ff; border:1px solid #ddd6fe; color:#6d28d9; font-size:11px; font-weight:700; letter-spacing:1px; text-transform:uppercase; padding:5px 12px; border-radius:999px; margin-bottom:14px;'>
                Account Activated
            </div>
            <h2 style='margin:0 0 12px 0; font-size:22px; font-weight:800; color:#0f172a; line-height:1.3;'>
                Welcome aboard, {safeName}!
            </h2>
            <p style='margin:0 0 16px 0; font-size:15px; line-height:1.65; color:#475569;'>
                Your <strong style='color:#0f172a;'>ALL In One</strong> account is ready. You now have full access to our complete suite of document conversion, compression, AI background removal, and ERP photo formatting tools.
            </p>

            <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='background:#f8fafc; border:1px solid #e2e8f0; border-radius:12px; margin:18px 0 22px 0;'>
                <tr>
                    <td style='padding:16px 18px;'>
                        <div style='font-size:12px; font-weight:800; text-transform:uppercase; letter-spacing:0.8px; color:#7c3aed; margin-bottom:10px;'>
                            Unlocked with Your Account
                        </div>
                        <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='font-size:14px; color:#334155; line-height:1.7;'>
                            <tr><td style='padding:2px 0;'>&#10003;&nbsp; <strong>2X High Quality Downloads</strong> </td></tr>
                            <tr><td style='padding:2px 0;'>&#10003;&nbsp; <strong>AI Background Remover</strong></td></tr>
                            <tr><td style='padding:2px 0;'>&#10003;&nbsp; <strong>Bi-Directional Converters</strong> (Word, PDF, Excel, PowerPoint, Images)</td></tr>
                        </table>
                    </td>
                </tr>
            </table>

            <table role='presentation' cellpadding='0' cellspacing='0' style='margin:24px 0 8px 0;'>
                <tr>
                    <td align='center' style='border-radius:10px; background:linear-gradient(135deg, #7c3aed 0%, #6366f1 100%); background-color:#7c3aed;'>
                        <a href='{SiteBaseUrl}' target='_blank' style='display:inline-block; padding:13px 28px; font-size:14px; font-weight:700; color:#ffffff; text-decoration:none; border-radius:10px;'>
                            Explore ALL In One Tools &rarr;
                        </a>
                    </td>
                </tr>
            </table>";

        await SendEmailAsync(toEmail, subject, BuildEmailShell("Welcome to ALL In One", innerContent));
    }

    // Sent when a user requests a password reset OTP
    public async Task SendOtpEmailAsync(string toEmail, string otpCode)
    {
        string safeOtp = WebUtility.HtmlEncode(otpCode);
        string subject = $"{safeOtp} is your Password Reset OTP — ALL In One";

        string innerContent = $@"
            <div style='display:inline-block; background:#f5f3ff; border:1px solid #ddd6fe; color:#6d28d9; font-size:11px; font-weight:700; letter-spacing:1px; text-transform:uppercase; padding:5px 12px; border-radius:999px; margin-bottom:14px;'>
                Security Verification
            </div>
            <h2 style='margin:0 0 12px 0; font-size:22px; font-weight:800; color:#0f172a; line-height:1.3;'>
                Password Reset Request
            </h2>
            <p style='margin:0 0 18px 0; font-size:15px; line-height:1.65; color:#475569;'>
                We received a request to reset the password for your <strong style='color:#0f172a;'>ALL In One</strong> account. Enter the 6-digit one-time verification code below to continue:
            </p>

            <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='margin:20px 0;'>
                <tr>
                    <td align='center' style='background:linear-gradient(135deg, #f5f3ff 0%, #eef2ff 100%); background-color:#f5f3ff; border:2px dashed #a78bfa; border-radius:14px; padding:22px 16px;'>
                        <div style='font-size:11px; font-weight:700; text-transform:uppercase; letter-spacing:1.4px; color:#6d28d9; margin-bottom:8px;'>
                            One-Time Password (OTP)
                        </div>
                        <div style='font-family:""Courier New"", Courier, monospace; font-size:34px; font-weight:800; letter-spacing:8px; color:#5b21b6; line-height:1.2;'>
                            {safeOtp}
                        </div>
                        <div style='font-size:12px; font-weight:600; color:#64748b; margin-top:10px;'>
                            Valid for <strong>15 minutes</strong> &bull; Do not share this code
                        </div>
                    </td>
                </tr>
            </table>

            <p style='margin:16px 0 0 0; font-size:13px; line-height:1.6; color:#64748b;'>
                If you did not request a password reset, you can safely ignore this email—your account remains secure.
            </p>";

        await SendEmailAsync(toEmail, subject, BuildEmailShell("Password Reset Verification", innerContent));
    }

    // Sent ONLY when password is changed
    public async Task SendPasswordChangedEmailAsync(string toEmail, string displayName)
    {
        string safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(displayName) ? "User" : displayName);
        string subject = "Password Changed Successfully — ALL In One";

        string innerContent = $@"
            <div style='display:inline-block; background:#ecfdf5; border:1px solid #a7f3d0; color:#047857; font-size:11px; font-weight:700; letter-spacing:1px; text-transform:uppercase; padding:5px 12px; border-radius:999px; margin-bottom:14px;'>
                Security Confirmation
            </div>
            <h2 style='margin:0 0 12px 0; font-size:22px; font-weight:800; color:#0f172a; line-height:1.3;'>
                Hello {safeName},
            </h2>
            <p style='margin:0 0 16px 0; font-size:15px; line-height:1.65; color:#475569;'>
                Your <strong style='color:#0f172a;'>ALL In One</strong> account password has been updated successfully. You can now sign in using your new password.
            </p>

            <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='background:#fef2f2; border:1px solid #fecaca; border-radius:12px; margin:18px 0 22px 0;'>
                <tr>
                    <td style='padding:14px 16px; font-size:13px; line-height:1.6; color:#991b1b;'>
                        <strong>Didn't make this change?</strong> If you did not authorize this password update, reset your password immediately or contact our support team.
                    </td>
                </tr>
            </table>

            <table role='presentation' cellpadding='0' cellspacing='0' style='margin:20px 0 8px 0;'>
                <tr>
                    <td align='center' style='border-radius:10px; background:linear-gradient(135deg, #7c3aed 0%, #6366f1 100%); background-color:#7c3aed;'>
                        <a href='{SiteBaseUrl}/Account/Login' target='_blank' style='display:inline-block; padding:12px 26px; font-size:14px; font-weight:700; color:#ffffff; text-decoration:none; border-radius:10px;'>
                            Sign In to Your Account &rarr;
                        </a>
                    </td>
                </tr>
            </table>";

        await SendEmailAsync(toEmail, subject, BuildEmailShell("Password Updated", innerContent));
    }

    private static string BuildEmailShell(string preheader, string bodyHtml)
    {
        return $@"<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='utf-8' />
    <meta name='viewport' content='width=device-width, initial-scale=1.0' />
    <title>{WebUtility.HtmlEncode(preheader)}</title>
</head>
<body style='margin:0; padding:0; background-color:#f3f4f8; font-family:-apple-system, BlinkMacSystemFont, ""Segoe UI"", Roboto, Helvetica, Arial, sans-serif; color:#0f172a; -webkit-font-smoothing:antialiased;'>
    <!-- Hidden Preheader -->
    <div style='display:none; max-height:0; overflow:hidden; opacity:0; mso-hide:all;'>
        {WebUtility.HtmlEncode(preheader)} — ALL In One: Images &amp; Doc Tools
    </div>

    <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='background-color:#f3f4f8; padding:28px 12px;'>
        <tr>
            <td align='center'>
                <!-- Main Container -->
                <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='max-width:580px; background-color:#ffffff; border:1px solid #e2e8f0; border-radius:18px; overflow:hidden; box-shadow:0 10px 28px rgba(109, 40, 217, 0.08);'>

                    <!-- Top Purple-Indigo Accent Strip -->
                    <tr>
                        <td style='height:5px; background:linear-gradient(90deg, #7c3aed 0%, #a855f7 50%, #6366f1 100%); background-color:#7c3aed; font-size:0; line-height:0;'>&nbsp;</td>
                    </tr>

                    <!-- Navbar Header with Logo + ALL In One / Images & Doc Tools -->
                    <tr>
                        <td style='padding:20px 28px; background:linear-gradient(135deg, #faf5ff 0%, #eef2ff 100%); background-color:#faf5ff; border-bottom:1px solid #e9d5ff;'>
                            <a href='{SiteBaseUrl}' target='_blank' style='text-decoration:none; display:inline-block;'>
                                <table role='presentation' cellpadding='0' cellspacing='0'>
                                    <tr>
                                        <td style='vertical-align:middle; padding-right:12px;'>
                                            <img src='{{{{LOGO_SRC}}}}' alt='ALL In One Logo' width='44' height='44' style='display:block; height:44px; width:auto; border:0;' />
                                        </td>
                                        <td style='vertical-align:middle;'>
                                            <div style='font-size:21px; font-weight:800; letter-spacing:-0.4px; color:#6d28d9; line-height:1.15;'>
                                                ALL In One
                                            </div>
                                            <div style='font-size:10px; font-weight:700; text-transform:uppercase; letter-spacing:1.6px; color:#64748b; margin-top:3px; line-height:1.1;'>
                                                Images &amp; Doc Tools
                                            </div>
                                        </td>
                                    </tr>
                                </table>
                            </a>
                        </td>
                    </tr>

                    <!-- Main Body Content -->
                    <tr>
                        <td style='padding:30px 28px 26px 28px;'>
                            {bodyHtml}

                            <div style='margin-top:26px; padding-top:18px; border-top:1px solid #e2e8f0; font-size:14px; color:#475569; line-height:1.6;'>
                                Best Regards,<br />
                                <strong style='color:#6d28d9;'>The ALL In One Team</strong>
                            </div>
                        </td>
                    </tr>

                    <!-- Footer -->
                    <tr>
                        <td style='padding:18px 28px; background-color:#f8fafc; border-top:1px solid #e2e8f0; text-align:center;'>
                            <div style='font-size:12px; font-weight:700; color:#475569; margin-bottom:4px;'>
                                ALL In One &bull; Images &amp; Doc Tools
                            </div>
                            <div style='font-size:11px; color:#94a3b8; line-height:1.5;'>
                                Fast, secure document conversion, resizing &amp; AI image formatting.<br />
                                &copy; {DateTime.UtcNow.Year} ALL In One. All rights reserved.
                            </div>
                        </td>
                    </tr>

                </table>
            </td>
        </tr>
    </table>
</body>
</html>";
    }
}