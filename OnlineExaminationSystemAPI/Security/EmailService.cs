using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;

namespace OnlineExaminationSystemAPI.Security
{
    public class EmailService
    {
        private static readonly HttpClient _http = new();
        private readonly SmtpSettings _settings;

        public EmailService(IOptions<SmtpSettings> settings)
        {
            _settings = settings.Value;
        }

        public async Task SendEmailAsync(string toEmail, string EmailBody, string Subject)
        {
            // Prefer Brevo HTTPS API (port 443) when configured — works on hosts that block SMTP ports
            if (!string.IsNullOrWhiteSpace(_settings.BrevoApiKey))
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
                req.Headers.Add("api-key", _settings.BrevoApiKey.Trim());
                req.Content = JsonContent.Create(new
                {
                    sender = new { name = _settings.FromName, email = _settings.FromEmail },
                    to = new[] { new { email = toEmail } },
                    subject = Subject,
                    htmlContent = EmailBody
                });

                using var res = await _http.SendAsync(req);
                if (!res.IsSuccessStatusCode)
                {
                    var err = await res.Content.ReadAsStringAsync();
                    throw new InvalidOperationException($"Brevo email failed ({(int)res.StatusCode}): {err}");
                }
                return;
            }

            using var message = new MailMessage();
            message.From = new MailAddress(_settings.FromEmail, _settings.FromName);
            message.To.Add(toEmail);
            message.Subject = Subject;
            message.Body = EmailBody;
            message.IsBodyHtml = true;

            using var smtp = new SmtpClient(_settings.Host, _settings.Port);
            smtp.EnableSsl = true;
            smtp.Credentials = new NetworkCredential(_settings.Username, _settings.Password);

            await smtp.SendMailAsync(message);
        }
    }

    public class SmtpSettings
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FromEmail { get; set; } = string.Empty;
        public string FromName { get; set; } = string.Empty;
        public string BrevoApiKey { get; set; } = string.Empty;
    }
}
