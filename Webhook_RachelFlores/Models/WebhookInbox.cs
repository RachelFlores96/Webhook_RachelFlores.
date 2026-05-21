namespace Webhook_RachelFlores.Models;

public sealed class WebhookInbox
{
    public long Id { get; set; }

    public Guid RequestId { get; set; } = Guid.NewGuid();

    public string? ExternalMessageId { get; set; }

    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public string PayloadJson { get; set; } = string.Empty;

    public string Status { get; set; } = WebhookStatuses.Pending;

    public int Attempts { get; set; }

    public DateTimeOffset? NextRetryAt { get; set; }

    public DateTimeOffset? ProcessingStartedAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public string? LastError { get; set; }

    public string? LockId { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}