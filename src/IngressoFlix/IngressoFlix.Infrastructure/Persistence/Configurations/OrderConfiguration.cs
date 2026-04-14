using IngressoFlix.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IngressoFlix.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id");
        builder.Property(o => o.BuyerEmail).HasColumnName("buyer_email").HasMaxLength(254).IsRequired();
        builder.Property(o => o.BuyerName).HasColumnName("buyer_name").HasMaxLength(200).IsRequired();
        builder.Property(o => o.Status).HasColumnName("status").HasConversion<string>();
        builder.Property(o => o.TotalAmount).HasColumnName("total_amount").HasPrecision(10, 2);
        builder.Property(o => o.CreatedAt).HasColumnName("created_at");
        builder.Property(o => o.ConfirmedAt).HasColumnName("confirmed_at");
        builder.Property(o => o.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(100);

        // Unique constraint para idempotência (evita pedidos duplicados em retentativas)
        builder.HasIndex(o => o.IdempotencyKey)
            .IsUnique()
            .HasFilter("idempotency_key IS NOT NULL")
            .HasDatabaseName("ux_orders_idempotency_key");

        builder.HasMany(o => o.Tickets)
            .WithOne()
            .HasForeignKey(t => t.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("tickets");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("id");
        builder.Property(t => t.OrderId).HasColumnName("order_id");
        builder.Property(t => t.EventId).HasColumnName("event_id");
        builder.Property(t => t.SeatId).HasColumnName("seat_id");
        builder.Property(t => t.SeatNumber).HasColumnName("seat_number").HasMaxLength(10);
        builder.Property(t => t.Section).HasColumnName("section").HasMaxLength(50);
        builder.Property(t => t.Price).HasColumnName("price").HasPrecision(10, 2);
        builder.Property(t => t.Status).HasColumnName("status").HasConversion<string>();
        builder.Property(t => t.IssuedAt).HasColumnName("issued_at");
        builder.Property(t => t.QrCode).HasColumnName("qr_code").HasMaxLength(20);

        // Unique constraint: um assento só pode ter 1 ticket ativo
        builder.HasIndex(t => t.SeatId)
            .IsUnique()
            .HasFilter("status = 'Active'")
            .HasDatabaseName("ux_tickets_seat_active");
    }
}

