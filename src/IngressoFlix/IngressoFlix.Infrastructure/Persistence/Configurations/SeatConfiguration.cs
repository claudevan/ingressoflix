using IngressoFlix.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IngressoFlix.Infrastructure.Persistence.Configurations;

internal sealed class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.ToTable("seats");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.EventId).HasColumnName("event_id");
        builder.Property(s => s.SeatNumber).HasColumnName("seat_number").HasMaxLength(10).IsRequired();
        builder.Property(s => s.Section).HasColumnName("section").HasMaxLength(50).IsRequired();
        builder.Property(s => s.Price).HasColumnName("price").HasPrecision(10, 2);
        builder.Property(s => s.Status).HasColumnName("status").HasConversion<string>();
        builder.Property(s => s.ReservedAt).HasColumnName("reserved_at");
        builder.Property(s => s.SoldAt).HasColumnName("sold_at");

        // RowVersion mapeado para coluna xmin do PostgreSQL — concorrência otimista
        builder.Property(s => s.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .IsRowVersion()
            .IsConcurrencyToken();

        // Unique constraint: impede venda dupla do mesmo assento num evento
        builder.HasIndex(s => new { s.EventId, s.SeatNumber, s.Section })
            .IsUnique()
            .HasDatabaseName("ux_seats_event_seat_section");

        // Índice para consultas de assentos por evento
        builder.HasIndex(s => new { s.EventId, s.Status })
            .HasDatabaseName("ix_seats_event_status");
    }
}

