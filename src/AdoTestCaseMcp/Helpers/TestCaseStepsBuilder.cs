using System.Security;
using System.Text;

namespace AdoTestCaseMcp.Helpers;

public static class TestCaseStepsBuilder
{
    public static string BuildStepsXml(IEnumerable<TestCaseStepInput> steps)
    {
        var stepList = steps.ToList();
        if (stepList.Count == 0)
            throw new ArgumentException("At least one step is required.", nameof(steps));

        var builder = new StringBuilder();
        var stepId = 2;
        foreach (var step in stepList)
        {
            if (string.IsNullOrWhiteSpace(step.Action))
                throw new ArgumentException("Each step must include an action.");
            if (string.IsNullOrWhiteSpace(step.ExpectedResult))
                throw new ArgumentException("Each step must include an expected result.");

            var action = FormatAction(step.Action);
            var expected = FormatExpected(step.ExpectedResult);
            builder.Append(
                $"<step id=\"{stepId}\" type=\"ValidateStep\">" +
                $"<parameterizedString isformatted=\"true\">{action}</parameterizedString>" +
                $"<parameterizedString isformatted=\"true\">{expected}</parameterizedString>" +
                "<description/></step>");
            stepId++;
        }

        var last = stepId - 1;
        return $"<steps id=\"0\" last=\"{last}\">{builder}</steps>";
    }

    // ADO Test Plans expect HTML tags inside parameterizedString to be entity-encoded
    // (e.g. &lt;DIV&gt;), not raw markup (<DIV>). Raw tags store in the API but render
    // as empty steps in the Test Plans UI.
    private static string FormatAction(string text) =>
        $"&lt;DIV&gt;&lt;DIV&gt;&lt;P&gt;{EncodeText(text)}&lt;/P&gt;&lt;/DIV&gt;&lt;/DIV&gt;";

    private static string FormatExpected(string text) =>
        $"&lt;DIV&gt;&lt;P&gt;{EncodeText(text)}&lt;/P&gt;&lt;/DIV&gt;";

    private static string EncodeText(string text)
    {
        var escaped = SecurityElement.Escape(text) ?? string.Empty;
        return escaped.Replace("&gt;", "&amp;gt;");
    }
}

public sealed class TestCaseStepInput
{
    public string Action { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
}
