using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Webhook_RachelFlores.Models;

namespace Webhook_RachelFlores.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<WebhookInbox> WebhookInbox { get; set; }
    public DbSet<VehicleEvent> VehicleEvents { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WebhookInbox>(entity =>
        {
            entity.ToTable("WebhookInbox");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.PayloadJson)
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(e => e.ExternalMessageId)
                .HasMaxLength(200);

            entity.Property(e => e.LockId)
                .HasMaxLength(100);

            entity.Property(e => e.LastError)
                .HasMaxLength(4000);

            entity.Property(e => e.RowVersion)
                .IsRowVersion();

            entity.HasIndex(e => e.RequestId)
                .IsUnique();

            entity.HasIndex(e => e.ExternalMessageId)
                .IsUnique()
                .HasFilter("[ExternalMessageId] IS NOT NULL");

            entity.HasIndex(e => new { e.Status, e.NextRetryAt, e.Id })
                .HasName("IX_WebhookInbox_Dequeue");

            entity.HasIndex(e => e.LockId)
                .HasName("IX_WebhookInbox_LockId");
        });

        modelBuilder.Entity<VehicleEvent>(entity =>
        {
            entity.ToTable("VehicleEvents");

            entity.HasKey(e => e.Id);

            entity.HasIndex(e => e.WebhookInboxId)
                .IsUnique();

            entity.HasIndex(e => new { e.Vin, e.FechaEnvio });

            entity.Property(e => e.Vin)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(e => e.Placa)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(e => e.Dispositivo)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(e => e.Evento)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(e => e.Orden)
                .HasMaxLength(100);

            entity.Property(e => e.Nombre)
                .HasMaxLength(150);

            entity.Property(e => e.Apellidos)
                .HasMaxLength(200);

            entity.Property(e => e.Correo)
                .HasMaxLength(250);

            entity.HasOne(e => e.WebhookInbox)
                .WithMany()
                .HasForeignKey(e => e.WebhookInboxId);
        });
    }
}
