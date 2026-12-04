using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace AllInOne.Services;

public class EmailService
{
    private readonly IConfiguration _config;

    public EmailService(IConfiguration config)
    {
        _config = config;
    }

    public async Task SendEmailAsync(string toEmail, string subject, string htmlMessage)
    {
        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(
            _config["EmailSettings:FromName"] ?? "All in One",
            _config["EmailSettings:FromEmail"] ?? "noreply@allinone.com"));
        email.To.Add(MailboxAddress.Parse(toEmail));
        email.Subject = subject;

        var builder = new BodyBuilder { HtmlBody = htmlMessage };
        email.Body = builder.ToMessageBody();

        using var smtp = new SmtpClient();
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
            await smtp.DisconnectAsync(true);
        }
    }

    // ONLY Sent when a user FIRST creates an account
    public async Task SendWelcomeEmailAsync(string toEmail, string displayName)
    {
        string subject = "Welcome to All in One!";
        string body = $@"
            <h2>Hello {displayName},</h2>
            <p>Welcome to All in One! Your account has been successfully created.</p>
            <p>You can now use high-quality downloads, resize PDFs, images, and more.</p>
            <br/>
            <p>Best Regards,<br/>The All in One Team</p>";

        await SendEmailAsync(toEmail, subject, body);
    }

    public async Task SendOtpEmailAsync(string toEmail, string otpCode)
    {
        string subject = "Your Password Reset OTP - All in One";
        string body = $@"
            <h2>Password Reset Request</h2>
            <p>You requested to reset your password. Use the following OTP code to proceed:</p>
            <h1 style='color: #2563eb; letter-spacing: 5px;'>{otpCode}</h1>
            <p>This code is valid for 15 minutes. If you did not request this, please ignore this email.</p>";

        await SendEmailAsync(toEmail, subject, body);
    }

    // ONLY Sent when password is changed
    public async Task SendPasswordChangedEmailAsync(string toEmail, string displayName)
    {
        string subject = "Password Changed Successfully - All in One";
        string body = $@"
            <h2>Hello {displayName},</h2>
            <p>Your password has been successfully changed. You can now log in to your account using your new password.</p>
            <p>If you did not make this change, please contact our support team immediately.</p>
            <br/>
            <p>Best Regards,<br/>The All in One Team</p>";

        await SendEmailAsync(toEmail, subject, body);
    }
}