using AdoTestCaseMcp.Helpers;
using Xunit;

namespace AdoTestCaseMcp.Tests;

public class TestCaseStepsBuilderTests
{
    [Fact]
    public void BuildStepsXml_usesEncodedHtmlInsideParameterizedStrings()
    {
        var xml = TestCaseStepsBuilder.BuildStepsXml([
            new TestCaseStepInput
            {
                Action = "Log in as an RMD-eligible participant.",
                ExpectedResult = "User is authenticated."
            }
        ]);

        Assert.Contains(
            "<parameterizedString isformatted=\"true\">&lt;DIV&gt;&lt;DIV&gt;&lt;P&gt;Log in as an RMD-eligible participant.&lt;/P&gt;&lt;/DIV&gt;&lt;/DIV&gt;</parameterizedString>",
            xml);
        Assert.Contains(
            "<parameterizedString isformatted=\"true\">&lt;DIV&gt;&lt;P&gt;User is authenticated.&lt;/P&gt;&lt;/DIV&gt;</parameterizedString>",
            xml);
        Assert.DoesNotContain("<DIV><DIV><P>", xml);
        Assert.DoesNotContain("<DIV><P>", xml);
    }

    [Fact]
    public void BuildStepsXml_encodesNavigationArrowsForAdo()
    {
        var xml = TestCaseStepsBuilder.BuildStepsXml([
            new TestCaseStepInput
            {
                Action = "Navigate More -> Withdrawals.",
                ExpectedResult = "Withdrawals landing screen loads."
            }
        ]);

        Assert.Contains("Navigate More -&amp;gt; Withdrawals.", xml);
    }

    [Fact]
    public void BuildStepsXml_encodesQuotesAndAngleBracketsInStepText()
    {
        var xml = TestCaseStepsBuilder.BuildStepsXml([
            new TestCaseStepInput
            {
                Action = "Tap \"< Back\".",
                ExpectedResult = "Page title displays \"Start Recurring RMDs\"."
            }
        ]);

        Assert.Contains("Tap &quot;&lt; Back&quot;.", xml);
        Assert.Contains("Page title displays &quot;Start Recurring RMDs&quot;.", xml);
    }

    [Fact]
    public void BuildStepsXml_assignsSequentialStepIdsStartingAtTwo()
    {
        var xml = TestCaseStepsBuilder.BuildStepsXml([
            new TestCaseStepInput { Action = "First action.", ExpectedResult = "First result." },
            new TestCaseStepInput { Action = "Second action.", ExpectedResult = "Second result." }
        ]);

        Assert.StartsWith("<steps id=\"0\" last=\"3\">", xml);
        Assert.Contains("<step id=\"2\" type=\"ValidateStep\">", xml);
        Assert.Contains("<step id=\"3\" type=\"ValidateStep\">", xml);
    }
}
