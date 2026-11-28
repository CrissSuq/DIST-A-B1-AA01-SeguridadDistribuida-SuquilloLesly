using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Notificaciones.Api.Services
{
    public class EmailService
    {
        private readonly IConfiguration _config;

        public EmailService(IConfiguration config)
        {
            _config = config;
        }

        public async Task EnviarAsync(string destinatario, string asunto, string cuerpoHtml, CancellationToken cancellationToken = default)
        {
            var host = _config["Smtp:Host"] ?? throw new InvalidOperationException("Smtp:Host no configurado.");
            var port = int.Parse(_config["Smtp:Port"] ?? "587");
            var user = _config["Smtp:User"] ?? throw new InvalidOperationException("Smtp:User no configurado.");
            var password = _config["Smtp:Password"] ?? throw new InvalidOperationException("Smtp:Password no configurado.");
            var fromName = _config["Smtp:FromName"] ?? "Sistema Seguridad Distribuida";
            var fromEmail = _config["Smtp:FromEmail"] ?? user;

            var mensaje = new MimeMessage();
            mensaje.From.Add(new MailboxAddress(fromName, fromEmail));
            mensaje.To.Add(MailboxAddress.Parse(destinatario));
            mensaje.Subject = asunto;
            mensaje.Body = new BodyBuilder { HtmlBody = cuerpoHtml }.ToMessageBody();

            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(host, port, SecureSocketOptions.StartTls, cancellationToken);
            await smtp.AuthenticateAsync(user, password, cancellationToken);
            await smtp.SendAsync(new MailKit.SendRequest(mensaje), cancellationToken);
            await smtp.DisconnectAsync(true, cancellationToken);
        }
    }
}
