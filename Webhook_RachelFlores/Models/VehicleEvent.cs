namespace Webhook_RachelFlores.Models;

public sealed class VehicleEvent
{
    public long Id { get; set; }

    public long WebhookInboxId { get; set; }

    public WebhookInbox? WebhookInbox { get; set; }

    public string Vin { get; set; } = string.Empty;

    public string Placa { get; set; } = string.Empty;

    public string Dispositivo { get; set; } = string.Empty;

    public DateTimeOffset? FechaEnvio { get; set; }

    public DateTimeOffset? FechaInicio { get; set; }

    public DateTimeOffset? FechaFinal { get; set; }

    public int? EventoId { get; set; }

    public string Evento { get; set; } = string.Empty;

    public string? Orden { get; set; }

    public string? Nombre { get; set; }

    public string? Apellidos { get; set; }

    public string? Correo { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
