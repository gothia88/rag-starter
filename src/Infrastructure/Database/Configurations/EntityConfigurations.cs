using System.Text.Json;
using RagStarter.Domain.Chat;
using RagStarter.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace RagStarter.Infrastructure.Database.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("documents");
        builder.HasKey(document => document.Id);

        builder.Property(document => document.FileName).HasMaxLength(260).IsRequired();
        builder.Property(document => document.ContentType).HasMaxLength(200).IsRequired();
        builder.Property(document => document.FailureReason).HasMaxLength(2000);

        builder.HasIndex(document => document.FileName).IsUnique();
    }
}

internal sealed class DocumentChunkConfiguration : IEntityTypeConfiguration<DocumentChunk>
{
    private static readonly ValueConverter<float[], string> EmbeddingConverter = new(
        vector => JsonSerializer.Serialize(vector, (JsonSerializerOptions?)null),
        json => JsonSerializer.Deserialize<float[]>(json, (JsonSerializerOptions?)null) ?? Array.Empty<float>());

    private static readonly ValueComparer<float[]> EmbeddingComparer = new(
        (left, right) => left!.SequenceEqual(right!),
        vector => vector.Aggregate(0, (hash, value) => HashCode.Combine(hash, value.GetHashCode())),
        vector => vector.ToArray());

    public void Configure(EntityTypeBuilder<DocumentChunk> builder)
    {
        builder.ToTable("document_chunks");
        builder.HasKey(chunk => chunk.Id);

        builder.Property(chunk => chunk.Text).IsRequired();
        builder.Property(chunk => chunk.Embedding)
            .HasConversion(EmbeddingConverter, EmbeddingComparer)
            .HasColumnType("TEXT");

        builder.HasIndex(chunk => new { chunk.DocumentId, chunk.Index }).IsUnique();

        builder.HasOne(chunk => chunk.Document)
            .WithMany(document => document.Chunks)
            .HasForeignKey(chunk => chunk.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversations");
        builder.HasKey(conversation => conversation.Id);

        builder.Property(conversation => conversation.Title).HasMaxLength(200).IsRequired();

        builder.HasIndex(conversation => conversation.CreatedAt);
    }
}

internal sealed class ConversationMessageConfiguration : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        builder.ToTable("conversation_messages");
        builder.HasKey(message => message.Id);

        builder.Property(message => message.Content).IsRequired();
        builder.Property(message => message.Citations).HasColumnType("TEXT");

        builder.HasIndex(message => new { message.ConversationId, message.CreatedAt });

        builder.HasOne(message => message.Conversation)
            .WithMany(conversation => conversation.Messages)
            .HasForeignKey(message => message.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
