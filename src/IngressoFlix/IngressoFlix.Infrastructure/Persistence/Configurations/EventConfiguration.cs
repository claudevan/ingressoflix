using IngressoFlix.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IngressoFlix.Infrastructure.Persistence.Configurations;

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("events");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasColumnName("description")
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(e => e.Location)
            .HasColumnName("location")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(e => e.StartsAt).HasColumnName("starts_at");
        builder.Property(e => e.EndsAt).HasColumnName("ends_at");
        builder.Property(e => e.Category).HasColumnName("category").HasConversion<string>();
        builder.Property(e => e.ImageUrl).HasColumnName("image_url");
        builder.Property(e => e.IsActive).HasColumnName("is_active");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at");

        // Índice para ordenação por data
        builder.HasIndex(e => e.StartsAt).HasDatabaseName("ix_events_starts_at");
        builder.HasIndex(e => e.IsActive).HasDatabaseName("ix_events_is_active");

        // Índice GIN para pg_trgm fuzzy search no título
        builder.HasIndex(e => e.Title)
            .HasDatabaseName("ix_events_title_trgm")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        // Índice GIN para pg_trgm no local
        builder.HasIndex(e => e.Location)
            .HasDatabaseName("ix_events_location_trgm")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        // Navegação — um evento tem muitos assentos
        builder.HasMany(e => e.Seats)
            .WithOne()
            .HasForeignKey(s => s.EventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

