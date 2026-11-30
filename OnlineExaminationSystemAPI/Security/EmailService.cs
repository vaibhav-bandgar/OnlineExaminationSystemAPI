using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;

namespace OnlineExaminationSystemAPI.Security
{
    public class EmailService
    {
        private readonly SmtpSettings _settings;


        public EmailService(IOptions<SmtpSettings> settings)
        {
            _settings = settings.Value;
        }

        public async Task SendEmailAsync(string toEmail, string EmailBody,string Subject)
        {
            

            using var message = new MailMessage();

            message.From = new MailAddress(
                _settings.FromEmail,
                _settings.FromName
            );

            message.To.Add(toEmail);
            message.Subject = Subject;
            message.Body = EmailBody;
            message.IsBodyHtml = true;

            using var smtp = new SmtpClient(_settings.Host, _settings.Port);

            smtp.EnableSsl = true;
            smtp.Credentials = new NetworkCredential(
                _settings.Username,
                _settings.Password
            );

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
    }

}
