using System.Reflection;
using NetArchTest.Rules;
using Shouldly;
using Xunit;

namespace RagStarter.ArchitectureTests;

public class LayerTests : BaseTest
{
    [Fact]
    public void SharedKernel_ShouldNotDependOn_AnyOtherLayer()
    {
        AssertNoDependency(
            SharedKernelAssembly,
            "RagStarter.Domain",
            "RagStarter.Application",
            "RagStarter.Infrastructure",
            "RagStarter.Api",
            "RagStarter.Web");
    }

    [Fact]
    public void Domain_ShouldNotDependOn_OuterLayers()
    {
        AssertNoDependency(
            DomainAssembly,
            "RagStarter.Application",
            "RagStarter.Infrastructure",
            "RagStarter.Api",
            "RagStarter.Web");
    }

    [Fact]
    public void Application_ShouldNotDependOn_InfrastructureOrHosts()
    {
        AssertNoDependency(
            ApplicationAssembly,
            "RagStarter.Infrastructure",
            "RagStarter.Api",
            "RagStarter.Web");
    }

    /// <summary>
    /// The whole point of Microsoft.Extensions.AI: the Application layer must talk to
    /// <c>IChatClient</c>, never to a provider SDK.
    /// </summary>
    [Fact]
    public void Application_ShouldNotDependOn_ProviderSdks()
    {
        AssertNoDependency(ApplicationAssembly, "OpenAI", "Azure.AI.OpenAI", "OllamaSharp");
    }

    [Fact]
    public void Infrastructure_ShouldNotDependOn_Hosts()
    {
        AssertNoDependency(InfrastructureAssembly, "RagStarter.Api", "RagStarter.Web");
    }

    private static void AssertNoDependency(Assembly assembly, params string[] forbiddenDependencies)
    {
        foreach (string dependency in forbiddenDependencies)
        {
            TestResult result = Types.InAssembly(assembly)
                .Should()
                .NotHaveDependencyOn(dependency)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Assembly '{assembly.GetName().Name}' must not depend on '{dependency}'.");
        }
    }
}
