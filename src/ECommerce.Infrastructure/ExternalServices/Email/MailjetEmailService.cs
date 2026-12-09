using ECommerce.Application.Interfaces.Email;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ECommerce.Infrastructure.ExternalServices.Email
{
    public class MailjetEmailService : IEmailService
    {
        private readonly MailjetSettings _settings;
        private readonly HttpClient _httpClient;

        public MailjetEmailService(IOptions<MailjetSettings> settings,HttpClient httpClient)
        {
            _settings = settings.Value;
            _httpClient = httpClient;
        }
        public async Task SendEmailAsync(
            string toEmail,
            string subject,
            string htmlBody,
            CancellationToken cancellationToken = default)
        {
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes(
                    $"{_settings.ApiKey}:{_settings.SecretKey}"));

            var payload = new
            {
                Messages = new[]
                {
                    new
                    {
                        From = new
                        {
                            Email = _settings.SenderEmail,
                            Name = _settings.SenderName
                        },
                        To = new[]
                        {
                            new
                            {
                                Email = toEmail
                            }
                        },
                        Subject = subject,
                        HTMLPart = htmlBody
                    }
                }
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post, "v3.1/send");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Basic", credentials);

            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var response = await _httpClient.SendAsync(
                request, cancellationToken);

            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content
                .ReadAsStringAsync(cancellationToken);

            using var document = JsonDocument.Parse(responseBody);

            var messages = document.RootElement
                .GetProperty("Messages");

            if (messages.GetArrayLength() != 1 ||
                messages[0].GetProperty("Status").GetString()
                    != "success")
            {
                throw new HttpRequestException(
                    "Mailjet failed to accept the email.");
            }
        }
    }
}
