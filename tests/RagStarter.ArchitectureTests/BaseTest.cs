using System.Reflection;

namespace RagStarter.ArchitectureTests;

public abstract class BaseTest
{
    protected static readonly Assembly SharedKernelAssembly = typeof(RagStarter.SharedKernel.Error).Assembly;

    protected static readonly Assembly DomainAssembly = typeof(RagStarter.Domain.Documents.Document).Assembly;

    protected static readonly Assembly ApplicationAssembly = typeof(RagStarter.Application.DependencyInjection).Assembly;

    protected static readonly Assembly InfrastructureAssembly = typeof(RagStarter.Infrastructure.DependencyInjection).Assembly;
}
