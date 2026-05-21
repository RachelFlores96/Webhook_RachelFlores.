using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Webhook_RachelFlores.Models;

public sealed class WebhookVehiculoRequest
{
    [Required]
    [JsonPropertyName("vin")]
    public string Vin { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("placa")]
    public string Placa { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("dispositivo")]
    public string Dispositivo { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("fechaenvio")]
    public DateTimeOffset? FechaEnvio { get; set; }

    [JsonPropertyName("fechainicio")]
    public DateTimeOffset? FechaInicio { get; set; }

    [JsonPropertyName("fechafinal")]
    public DateTimeOffset? FechaFinal { get; set; }

    [JsonPropertyName("eventoId")]
    public int? EventoId { get; set; }

    [Required]
    [JsonPropertyName("evento")]
    public string Evento { get; set; } = string.Empty;

    [JsonPropertyName("orden")]
    public string? Orden { get; set; }

    [JsonPropertyName("nombre")]
    public string? Nombre { get; set; }

    [JsonPropertyName("apellidos")]
    public string? Apellidos { get; set; }

    [EmailAddress]
    [JsonPropertyName("correo")]
    public string? Correo { get; set; }
}
