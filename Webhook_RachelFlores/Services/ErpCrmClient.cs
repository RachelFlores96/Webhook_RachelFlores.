using System.Net.Http.Json;
using Webhook_RachelFlores.Models;

namespace Webhook_RachelFlores.Services;

public sealed class ErpCrmClient : IErpCrmClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ErpCrmClient> _logger;

    public ErpCrmClient(
        HttpClient httpClient,
        ILogger<ErpCrmClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task EnviarAsync(
        WebhookVehiculoRequest request,
        Guid requestId,
        CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/eventos-vehiculo");

        httpRequest.Headers.Add("Idempotency-Key", requestId.ToString("N"));

        httpRequest.Content = JsonContent.Create(request);

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            _logger.LogWarning(
                "ERP/CRM respondió error. StatusCode: {StatusCode}. Body: {Body}",
                response.StatusCode,
                responseBody);
        }

        response.EnsureSuccessStatusCode();
    }
}