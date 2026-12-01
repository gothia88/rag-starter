using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace RagStarter.IntegrationTests;

/// <summary>
/// Boots the real API with:
/// - the deterministic model provider (no Ollama, no network, no API keys), and
/// - a throwaway SQLite database file.
/// </summary>
public sealed class RagApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"rag-integration-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:Provider"] = "Deterministic",
                ["AI:EmbeddingDimensions"] = "64",
                ["ConnectionStrings:Database"] = $"Data Source={_databasePath}",
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

        foreach (string path in new[] { _databasePath, _databasePath + "-shm", _databasePath + "-wal" })
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // Best effort on Windows.
            }
        }
    }
}
