using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace SportFacilityHub.Services
{
    public class EmailSendResult
    {
        public bool Success { get; set; }
        /// <summary>Human-readable reason, populated whenever Success is false.</summary>
        public string Error { get; set; }
    }

    public interface IEmailService
    {
        /// <summary>Returns true if the email was actually sent via SMTP.</summary>
        Task<bool> SendAsync(string toEmail, string subject, string body, bool isHtml = false);

        /// <summary>
        /// Same as SendAsync but returns the SPECIFIC failure reason
        /// instead of just true/false - used by the Diagnostics > Test
        /// Email page so the exact problem shows up on screen instead of
        /// only in the server's log output.
        /// </summary>
        Task<EmailSendResult> SendWithDetailsAsync(string toEmail, string subject, string body, bool isHtml = false,
            byte[] attachmentBytes = null, string attachmentFileName = null);
    }

    /// <summary>
    /// Sends mail via MailKit - NOT the built-in System.Net.Mail.SmtpClient,
    /// which Microsoft itself flags as a legacy component with real,
    /// widely-reported problems negotiating modern TLS/authentication
    /// against Gmail, Outlook, and most other providers. MailKit is the
    /// standard replacement and is what actually gets emails delivered.
    ///
    /// Configure under the "Smtp" section of appsettings.json; see README
    /// for exact Gmail/Outlook/Mailtrap setup steps.
    ///
    /// If SMTP isn't configured or the send fails, this fails soft (logs a
    /// SPECIFIC reason, returns false) rather than crashing registration/
    /// reset - the calling controller then falls back to showing the OTP
    /// code directly on screen when Smtp:DevFallbackShowCode is enabled.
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

        public async Task<bool> SendAsync(string toEmail, string subject, string body, bool isHtml = false) =>
            (await SendWithDetailsAsync(toEmail, subject, body, isHtml)).Success;

        public async Task<EmailSendResult> SendWithDetailsAsync(string toEmail, string subject, string body, bool isHtml = false,
            byte[] attachmentBytes = null, string attachmentFileName = null)
        {
            var section = _config.GetSection("Smtp");
            var host = section["Host"];
            var username = section["Username"];
            var password = section["Password"];

            if (string.IsNullOrWhiteSpace(host))
            {
                var msg = "Smtp:Host is blank in appsettings.json. Fill in the whole Smtp section (Host, Username, Password), then rebuild and restart the app.";
                _logger.LogWarning("EMAIL NOT SENT for {ToEmail}: {Reason}", toEmail, msg);
                return new EmailSendResult { Success = false, Error = msg };
            }
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                var msg = "Smtp:Username or Smtp:Password is blank in appsettings.json.";
                _logger.LogWarning("EMAIL NOT SENT for {ToEmail}: {Reason}", toEmail, msg);
                return new EmailSendResult { Success = false, Error = msg };
            }

            var port = int.Parse(section["Port"] ?? "587");
            var fromAddress = string.IsNullOrWhiteSpace(section["FromEmail"]) ? username : section["FromEmail"];

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(section["FromName"] ?? "Sport Facility Hub", fromAddress));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;

            if (attachmentBytes != null)
            {
                var builder = new BodyBuilder { HtmlBody = isHtml ? body : null, TextBody = isHtml ? null : body };
                builder.Attachments.Add(attachmentFileName ?? "attachment.pdf", attachmentBytes);
                message.Body = builder.ToMessageBody();
            }
            else
            {
                message.Body = isHtml ? new TextPart("html") { Text = body } : new TextPart("plain") { Text = body };
            }

            try
            {
                using var client = new SmtpClient();

                // Port 465 = implicit TLS from the first byte (SslOnConnect).
                // Port 587 (and most others) = plaintext connect, then
                // upgrade via STARTTLS. Using the wrong one for a given
                // port is the single most common cause of SMTP connection
                // failures, so this picks automatically based on the
                // configured port instead of assuming.
                var socketOptions = port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

                await client.ConnectAsync(host, port, socketOptions);
                await client.AuthenticateAsync(username, password);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _logger.LogInformation("Email sent to {ToEmail}.", toEmail);
                return new EmailSendResult { Success = true };
            }
            catch (AuthenticationException ex)
            {
                // Almost always: using a normal account password instead of
                // an App Password (Gmail/Yahoo require one when 2FA is on),
                // or a typo in Username/Password.
                var msg = "The mail server rejected the login (wrong Username/Password). " +
                          "For Gmail/Yahoo/Outlook: you must use an App Password, not your normal account password.";
                _logger.LogError(ex, "EMAIL NOT SENT for {ToEmail}: {Reason}", toEmail, msg);
                return new EmailSendResult { Success = false, Error = $"{msg} (Technical: {ex.Message})" };
            }
            catch (SmtpCommandException ex)
            {
                var msg = $"The mail server rejected the request. Server said: \"{ex.Message}\"";
                _logger.LogError(ex, "EMAIL NOT SENT for {ToEmail}: {Reason}", toEmail, msg);
                return new EmailSendResult { Success = false, Error = msg };
            }
            catch (SmtpProtocolException ex)
            {
                var msg = "Lost connection to the mail server mid-send. Check Smtp:Host/Port, and that nothing " +
                          "(firewall, antivirus, VPN) is blocking outbound SMTP traffic.";
                _logger.LogError(ex, "EMAIL NOT SENT for {ToEmail}: {Reason}", toEmail, msg);
                return new EmailSendResult { Success = false, Error = $"{msg} (Technical: {ex.Message})" };
            }
            catch (System.Net.Sockets.SocketException ex)
            {
                // Could not even reach the server - wrong host/port,
                // no internet, or the port is blocked outbound (common on
                // some university/corporate/residential networks for
                // ports 25/587/465).
                var msg = $"Could not connect to {host}:{port} at all. Check Smtp:Host/Port are correct, your internet " +
                          "connection works, and your network isn't blocking outbound SMTP ports (common on some " +
                          "university/corporate Wi-Fi - try a phone hotspot to test).";
                _logger.LogError(ex, "EMAIL NOT SENT for {ToEmail}: {Reason}", toEmail, msg);
                return new EmailSendResult { Success = false, Error = $"{msg} (Technical: {ex.Message})" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "EMAIL NOT SENT for {ToEmail}: unexpected error.", toEmail);
                return new EmailSendResult { Success = false, Error = $"Unexpected error: {ex.Message}" };
            }
        }
    }
}
