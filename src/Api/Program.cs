using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using RagStarter.Api.Endpoints.Chat;
using RagStarter.Api.Endpoints.Documents;
using RagStarter.Api.Infrastructure;
using RagStarter.Application;
using RagStarter.Infrastructure;
using RagStarter.Infrastructure.Database;
using OpenTelemetry.Resources;
using Scalar.AspNetCore;
using Serilog;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration));

builder.Services.AddOpenApi();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>("database");

// Model calls are traced with the GenAI semantic conventions by UseOpenTelemetry()
// inside AddAi(); this adds the ASP.NET Core side and an OTLP exporter.
builder.Services
    .AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("rag-starter"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation());

if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    builder.Services.AddOpenTelemetry().UseOtlpExporter();
}

WebApplication app = builder.Build();

// Apply pending migrations on startup. Fine for a starter; use a migration job
// (or `dotnet ef database update`) in a multi-instance deployment.
using (IServiceScope scope = app.Services.CreateScope())
{
    ApplicationDbContext database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await database.Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseSerilogRequestLogging();

app.MapDocumentEndpoints();
app.MapChatEndpoints();

app.MapHealthChecks("/health");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
