using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using Webhook_RachelFlores.Data;
using Webhook_RachelFlores.Models;

namespace Webhook_RachelFlores.Services;

public sealed class WebhookProcessorService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<WebhookProcessorService> _logger;

    public WebhookProcessorService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<WebhookProcessorService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delaySeconds = _configuration.GetValue<int?>("WebhookProcessor:DelaySeconds") ?? 2;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var batchSize = _configuration.GetValue<int?>("WebhookProcessor:BatchSize") ?? 100;

                var items = await ClaimBatchAsync(batchSize, stoppingToken);

                if (items.Count == 0)
                {
                    _logger.LogInformation("No hay webhooks pendientes para procesar.");

                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                    continue;
                }

                _logger.LogInformation(
                    "Se tomaron {Count} webhooks para procesar.",
                    items.Count);

                foreach (var item in items)
                {
                    _logger.LogInformation(
                        "Procesando WebhookInbox Id {WebhookInboxId}, RequestId {RequestId}.",
                        item.Id,
                        item.RequestId);

                    await ProcessItemAsync(item, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Cierre normal de la aplicación.
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error general en WebhookProcessorService.");

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
            }
        }
    }

    private async Task<List<WebhookInbox>> ClaimBatchAsync(
    int batchSize,
    CancellationToken cancellationToken)
    {
        var lockId = $"{Environment.MachineName}-{Guid.NewGuid():N}";

        await using var scope = _scopeFactory.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.ExecuteSqlInterpolatedAsync($@"
;WITH ToClaim AS
(
    SELECT TOP ({batchSize}) Id
    FROM dbo.WebhookInbox WITH (READPAST, UPDLOCK, ROWLOCK)
    WHERE
        (
            Status = N'Pending'
            OR Status = N'Failed'
            OR (Status = N'Processing' AND LockedUntil <= SYSDATETIMEOFFSET())
        )
        AND (NextRetryAt IS NULL OR NextRetryAt <= SYSDATETIMEOFFSET())
    ORDER BY Id
)
UPDATE dbo.WebhookInbox
SET
    Status = N'Processing',
    LockId = {lockId},
    LockedUntil = DATEADD(minute, 5, SYSDATETIMEOFFSET()),
    ProcessingStartedAt = SYSDATETIMEOFFSET()
WHERE Id IN (SELECT Id FROM ToClaim);
", cancellationToken);

        var items = await db.WebhookInbox
            .AsNoTracking()
            .Where(x => x.LockId == lockId)
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);

        return items;
    }

    private async Task ProcessItemAsync(
        WebhookInbox item,
        CancellationToken cancellationToken)
    {
        WebhookVehiculoRequest? request;

        try
        {
            request = JsonSerializer.Deserialize<WebhookVehiculoRequest>(
                item.PayloadJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (request is null)
            {
                throw new InvalidOperationException("El payload JSON no pudo deserializarse.");
            }
        }
        catch (Exception ex)
        {
            await MarkAsDeadLetterAsync(item.Id, ex, cancellationToken);
            return;
        }

        try
        {
            await SaveVehicleEventAsync(item.Id, request, cancellationToken);

            await SendToErpCrmAsync(item.RequestId, request, cancellationToken);

            await MarkCompletedAsync(item.Id, cancellationToken);
        }
        catch (Exception ex)
        {
            await MarkFailedAsync(item.Id, ex, cancellationToken);
        }
    }

    private async Task SaveVehicleEventAsync(
    long webhookInboxId,
    WebhookVehiculoRequest request,
    CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var alreadyExists = await db.VehicleEvents
            .AnyAsync(x => x.WebhookInboxId == webhookInboxId, cancellationToken);

        if (alreadyExists)
        {
            return;
        }

        var vehicleEvent = new VehicleEvent
        {
            WebhookInboxId = webhookInboxId,
            Vin = request.Vin,
            Placa = request.Placa,
            Dispositivo = request.Dispositivo,
            FechaEnvio = request.FechaEnvio,
            FechaInicio = request.FechaInicio,
            FechaFinal = request.FechaFinal,
            EventoId = request.EventoId,
            Evento = request.Evento,
            Orden = request.Orden,
            Nombre = request.Nombre,
            Apellidos = request.Apellidos,
            Correo = request.Correo,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.VehicleEvents.Add(vehicleEvent);

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SendToErpCrmAsync(
        Guid requestId,
        WebhookVehiculoRequest request,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var erpCrmClient = scope.ServiceProvider.GetRequiredService<IErpCrmClient>();

        await erpCrmClient.EnviarAsync(request, requestId, cancellationToken);
    }

    private async Task MarkCompletedAsync(
        long webhookInboxId,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var inbox = await db.WebhookInbox
            .FirstAsync(x => x.Id == webhookInboxId, cancellationToken);

        inbox.Status = WebhookStatuses.Completed;
        inbox.ProcessedAt = DateTimeOffset.UtcNow;
        inbox.LastError = null;
        inbox.LockId = null;
        inbox.LockedUntil = null;
        inbox.NextRetryAt = null;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task MarkFailedAsync(
        long webhookInboxId,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var maxAttempts = _configuration.GetValue<int?>("WebhookProcessor:MaxAttempts") ?? 10;

        await using var scope = _scopeFactory.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var inbox = await db.WebhookInbox
            .FirstAsync(x => x.Id == webhookInboxId, cancellationToken);

        inbox.Attempts++;

        if (inbox.Attempts >= maxAttempts)
        {
            inbox.Status = WebhookStatuses.DeadLetter;
            inbox.ProcessedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            inbox.Status = WebhookStatuses.Failed;
            inbox.NextRetryAt = DateTimeOffset.UtcNow.Add(GetBackoff(inbox.Attempts));
        }

        inbox.LastError = Truncate(exception.ToString(), 4000);
        inbox.LockId = null;
        inbox.LockedUntil = null;

        await db.SaveChangesAsync(cancellationToken);

        _logger.LogWarning(
            exception,
            "Falló el procesamiento del webhook {WebhookInboxId}. Intento {Attempt}.",
            webhookInboxId,
            inbox.Attempts);
    }

    private async Task MarkAsDeadLetterAsync(
        long webhookInboxId,
        Exception exception,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var inbox = await db.WebhookInbox
            .FirstAsync(x => x.Id == webhookInboxId, cancellationToken);

        inbox.Status = WebhookStatuses.DeadLetter;
        inbox.ProcessedAt = DateTimeOffset.UtcNow;
        inbox.LastError = Truncate(exception.ToString(), 4000);
        inbox.LockId = null;
        inbox.LockedUntil = null;

        await db.SaveChangesAsync(cancellationToken);
    }

    private static TimeSpan GetBackoff(int attempts)
    {
        var seconds = Math.Min(300, Math.Pow(2, attempts) * 5);

        return TimeSpan.FromSeconds(seconds);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maxLength
            ? value
            : value[..maxLength];
    }
}