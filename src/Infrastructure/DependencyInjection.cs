using RagStarter.Application.Abstractions.Data;
using RagStarter.Application.Abstractions.Documents;
using RagStarter.Infrastructure.Ai;
using RagStarter.Infrastructure.Database;
using RagStarter.Infrastructure.Documents;
using RagStarter.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace RagStarter.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Read the connection string when the DbContext is resolved so a host can
        // override configuration after service registration (used by the tests).
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(
            configuration.GetConnectionString("Database") ?? "Data Source=rag.db"));

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<ApplicationDbContext>());

        services.AddScoped<IDocumentTextExtractor, FileTextExtractor>();
        services.AddScoped<ITextChunker, ParagraphTextChunker>();
        services.AddScoped<IDocumentRetriever, SqliteDocumentRetriever>();

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        services.AddAi(configuration);

        return services;
    }
}
