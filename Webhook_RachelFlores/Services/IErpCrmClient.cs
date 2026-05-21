using Webhook_RachelFlores.Models;

namespace Webhook_RachelFlores.Services;

public interface IErpCrmClient
{
    Task EnviarAsync(
        WebhookVehiculoRequest request,
        Guid requestId,
        CancellationToken cancellationToken);
}
