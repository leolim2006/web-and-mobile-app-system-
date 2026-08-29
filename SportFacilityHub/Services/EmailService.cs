using System.Net;
using System.Net.Mail;

namespace SportFacilityHub.Services
{
    public interface IEmailService
    {
        /// <summary>Returns true if the email was actually sent via SMTP.</summary>
        Task<bool> SendAsync(string toEmail, string subject, string body);
    }

    /// <summary>
    /// Sends mail via plain SMTP (System.Net.Mail - no extra NuGet package
    /// needed). Configure under the "Smtp" section of appsettings.json; see
    /// README for Gmail/Outlook/etc. setup notes.
    ///
    /// If SMTP isn't configured or the send fails, this fails soft (logs a
    /// SPECIFIC reason, returns false) rather than crashing registration/
    /// reset - the calling controller then falls back to showing the OTP
    /// code directly on screen when Smtp:DevFallbackShowCode is enabled, so
    /// the feature is still demoable without a real mail server configured.
    ///
    /// Seeing the OTP code on screen instead of in an actual email nearly
    /// always means Smtp:Host/Username/Password in appsettings.json are
    /// still blank - check the Output window for the exact reason logged
    /// here before assuming something is broken.
    /// </summary>
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration config, ILogger<EmailService> logger)
        {
            _config = config;
            _logger = logger;
        }

        public async Task<bool> SendAsync(string toEmail, string subject, string body)
        {
            var section = _config.GetSection("Smtp");
            var host = section["Host"];
            var username = section["Username"];
            var password = section["Password"];

            if (string.IsNullOrWhiteSpace(host))
            {
                _logger.LogWarning(
                    "EMAIL NOT SENT: Smtp:Host is blank in appsettings.json - fill in the Smtp section (Host, Username, Password) to send real emails. Falling back to on-screen code for {ToEmail}.",
                    toEmail);
                return false;
            }
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning(
                    "EMAIL NOT SENT: Smtp:Username or Smtp:Password is blank in appsettings.json. Falling back to on-screen code for {ToEmail}.",
                    toEmail);
                return false;
            }

            try
            {
                using var client = new SmtpClient(host, int.Parse(section["Port"] ?? "587"))
                {
                    EnableSsl = bool.Parse(section["EnableSsl"] ?? "true"),
                    Credentials = new NetworkCredential(username, password)
                };

                var fromAddress = string.IsNullOrWhiteSpace(section["FromEmail"]) ? username : section["FromEmail"];
                using var message = new MailMessage
                {
                    From = new MailAddress(fromAddress, section["FromName"] ?? "Sport Facility Hub"),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = false
                };
                message.To.Add(toEmail);

                await client.SendMailAsync(message);
                _logger.LogInformation("Email sent to {ToEmail}.", toEmail);
                return true;
            }
            catch (SmtpFailedRecipientException ex)
            {
                _logger.LogError(ex, "EMAIL NOT SENT: the recipient address {ToEmail} was rejected by the mail server - double check it's a real address.", toEmail);
                return false;
            }
            catch (SmtpException ex)
            {
                // Almost always wrong credentials (e.g. a Gmail account
                // password instead of an App Password) or the host/port
                // being blocked - ex.Message from .NET's SmtpClient
                // usually says exactly which.
                _logger.LogError(ex, "EMAIL NOT SENT: SMTP server rejected the request for {ToEmail} - check Smtp:Host/Port/Username/Password in appsettings.json. Server said: {ServerMessage}", toEmail, ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "EMAIL NOT SENT: unexpected error sending to {ToEmail}.", toEmail);
                return false;
            }
        }
    }
}
