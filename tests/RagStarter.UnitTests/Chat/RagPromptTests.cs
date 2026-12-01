using RagStarter.Application.Chat.Ask;
using Shouldly;
using Xunit;

namespace RagStarter.UnitTests.Chat;

public class RagPromptTests
{
    [Fact]
    public void BuildContext_NumbersCitationsAndIncludesFileNames()
    {
        Guid documentId = Guid.NewGuid();

        var citations = new List<Citation>
        {
            new(documentId, "policy.md", 0, "Refunds are processed within 5 days.", 0.91),
            new(documentId, "faq.md", 2, "Contact support for exceptions.", 0.72),
        };

        string context = RagPrompt.BuildContext(citations);

        context.ShouldStartWith("CONTEXT:");
        context.ShouldContain("[1] policy.md (chunk 1)");
        context.ShouldContain("[2] faq.md (chunk 3)");
        context.ShouldContain("Refunds are processed within 5 days.");
    }

    [Fact]
    public void SystemPrompt_ForbidsInventingFacts()
    {
        RagPrompt.SystemPrompt.ShouldContain("Never invent facts");
    }
}
