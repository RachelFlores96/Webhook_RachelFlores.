using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Webhook_RachelFlores.Data;
using Webhook_RachelFlores.Models;

namespace Webhook_RachelFlores.Controllers;

[ApiController]
[Route("api/webhooks/vehiculos")]
public sealed class VehiculosWebhookController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<VehiculosWebhookController> _logger;

    public VehiculosWebhookController(
        AppDbContext db,
        ILogger<VehiculosWebhookController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> RecibirAsync(
        [FromBody] WebhookVehiculoRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var externalMessageId = Request.Headers["X-Webhook-Id"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(externalMessageId))
        {
            externalMessageId = null;
        }
        else
        {
            externalMessageId = externalMessageId.Trim();
        }

        var payloadJson = JsonSerializer.Serialize(request);

        var inbox = new WebhookInbox
        {
            ExternalMessageId = externalMessageId,
            PayloadJson = payloadJson,
            Status = WebhookStatuses.Pending,
            ReceivedAt = DateTimeOffset.UtcNow
        };

        try
        {
            _db.WebhookInbox.Add(inbox);

            await _db.SaveChangesAsync(cancellationToken);

            return Accepted(new
            {
                message = "Webhook recibido y guardado correctamente.",
                requestId = inbox.RequestId,
                status = inbox.Status
            });
        }
        catch (DbUpdateException ex) when (IsDuplicateKeyException(ex) && externalMessageId is not null)
        {
            var existing = await _db.WebhookInbox
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ExternalMessageId == externalMessageId, cancellationToken);

            return Accepted(new
            {
                message = "Webhook duplicado recibido. Ya estaba registrado.",
                requestId = existing?.RequestId,
                status = existing?.Status
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo guardar el webhook en WebhookInbox.");

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "No se pudo guardar el webhook. El emisor debe reintentar.",
                detail = "La petición no se considera aceptada porque no fue persistida."
            });
        }
    }

    private static bool IsDuplicateKeyException(DbUpdateException exception)
    {
        if (exception.InnerException is not SqlException sqlException)
        {
            return false;
        }

        foreach (SqlError error in sqlException.Errors)
        {
            if (error.Number is 2601 or 2627)
            {
                return true;
            }
        }

        return false;
    }
}
