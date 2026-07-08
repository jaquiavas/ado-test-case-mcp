using System.ComponentModel;
using AdoTestCaseMcp.Helpers;
using AdoTestCaseMcp.Services;
using ModelContextProtocol.Server;

namespace AdoTestCaseMcp.Tools;

[McpServerToolType]
[Description("Azure DevOps read tools for story and test plan discovery during test case authoring")]
public class TestCaseReadTools
{
    private readonly AzureDevOpsService _adoService;

    public TestCaseReadTools(AzureDevOpsService adoService)
    {
        _adoService = adoService;
    }

    [McpServerTool(Name = "azure_devops_get_story_for_test_planning")]
    [Description("Get a story / PBI with title, description, acceptance criteria, area, iteration, tags, and state for drafting test cases.")]
    public async Task<string> GetStoryForTestPlanning(
        [Description("Story / PBI work item ID")] int storyId,
        CancellationToken cancellationToken = default)
    {
        var story = await _adoService.GetStoryForTestPlanningAsync(storyId, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(story);
    }

    [McpServerTool(Name = "azure_devops_test_plans")]
    [Description("List test plans in a project. Optionally filter by name substring.")]
    public async Task<string> GetTestPlans(
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        [Description("Optional case-insensitive name filter, for example ReadySave")] string? nameContains = null,
        CancellationToken cancellationToken = default)
    {
        var plans = await _adoService.GetTestPlansAsync(project, nameContains, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(plans);
    }

    [McpServerTool(Name = "azure_devops_test_suites")]
    [Description("List all test suites in a test plan, including parent suite relationships.")]
    public async Task<string> GetTestSuites(
        [Description("Test plan ID")] int testPlanId,
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        CancellationToken cancellationToken = default)
    {
        var suites = await _adoService.GetTestSuitesAsync(project, testPlanId, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(suites);
    }
}
