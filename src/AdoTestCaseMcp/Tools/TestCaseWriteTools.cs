using System.ComponentModel;
using System.Text.Json;
using AdoTestCaseMcp.Helpers;
using AdoTestCaseMcp.Models;
using AdoTestCaseMcp.Services;
using ModelContextProtocol.Server;

namespace AdoTestCaseMcp.Tools;

[McpServerToolType]
[Description("Azure DevOps test case creation and management tools for QA workflows")]
public class TestCaseWriteTools
{
    private readonly AzureDevOpsService _adoService;

    public TestCaseWriteTools(AzureDevOpsService adoService)
    {
        _adoService = adoService;
    }

    [McpServerTool(Name = "azure_devops_test_configurations")]
    [Description("List test configurations (for example Chrome, Android, iOS) available in an Azure DevOps project.")]
    public async Task<string> GetTestConfigurations(
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        CancellationToken cancellationToken = default)
    {
        var configs = await _adoService.GetTestConfigurationsAsync(project, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(configs);
    }

    [McpServerTool(Name = "azure_devops_create_test_case")]
    [Description("Create an Azure DevOps Test Case with Action/Expected Result steps, link it to a story, and optionally add it to a test suite.")]
    public async Task<string> CreateTestCase(
        [Description("Title of the test case")] string title,
        [Description("JSON array of steps. Each step needs action and expectedResult. Example: [{\"action\":\"Log in\",\"expectedResult\":\"User is authenticated\"}]")] string stepsJson,
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        [Description("Parent story / PBI / requirement work item ID")] int? storyId = null,
        [Description("Test plan ID when adding the case to a suite")] int? testPlanId = null,
        [Description("Test suite ID when adding the case to a suite")] int? testSuiteId = null,
        [Description("Test configuration name when adding to a suite. Defaults to Chrome.")] string? configurationName = null,
        [Description("Area path, for example Portfolio\\Team Champagne")] string? areaPath = null,
        [Description("Iteration path")] string? iterationPath = null,
        [Description("Initial state. Defaults to Design.")] string? state = null,
        [Description("Semicolon-separated tags")] string? tags = null,
        CancellationToken cancellationToken = default)
    {
        var steps = ParseSteps(stepsJson);
        var request = new CreateTestCaseRequest
        {
            Title = title,
            StoryId = storyId,
            TestPlanId = testPlanId,
            TestSuiteId = testSuiteId,
            ConfigurationName = configurationName,
            AreaPath = areaPath,
            IterationPath = iterationPath,
            State = state,
            Tags = tags,
            Steps = steps
        };

        var result = await _adoService.CreateTestCaseAsync(project, request, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(result);
    }

    [McpServerTool(Name = "azure_devops_create_test_cases_batch")]
    [Description("Create multiple Azure DevOps Test Cases from a JSON document. Supports shared defaults plus per-case overrides.")]
    public async Task<string> CreateTestCasesBatch(
        [Description("JSON document string or absolute path to a JSON file")] string batchJsonOrFilePath,
        CancellationToken cancellationToken = default)
    {
        var json = await ReadJsonInputAsync(batchJsonOrFilePath);
        var batch = JsonSerializer.Deserialize<CreateTestCasesBatchRequest>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Batch JSON could not be parsed.");

        if (batch.TestCases.Count == 0)
            throw new InvalidOperationException("Batch JSON must include at least one test case.");

        var results = new List<CreateTestCaseResult>();
        foreach (var testCase in batch.TestCases)
        {
            var request = new CreateTestCaseRequest
            {
                Title = testCase.Title,
                StoryId = testCase.StoryId ?? batch.StoryId,
                TestPlanId = batch.TestPlanId,
                TestSuiteId = batch.TestSuiteId,
                ConfigurationName = batch.ConfigurationName,
                AreaPath = batch.AreaPath,
                IterationPath = batch.IterationPath,
                State = batch.State,
                Tags = testCase.Tags,
                Steps = testCase.Steps
            };

            var result = await _adoService.CreateTestCaseAsync(batch.Project, request, cancellationToken);
            results.Add(result);
        }

        return ResponseHelper.SerializeAndTruncate(new
        {
            count = results.Count,
            results
        });
    }

    [McpServerTool(Name = "azure_devops_update_test_case_steps")]
    [Description("Replace the steps on an existing Azure DevOps Test Case using Action/Expected Result pairs.")]
    public async Task<string> UpdateTestCaseSteps(
        [Description("Existing test case work item ID")] int testCaseId,
        [Description("JSON array of steps. Each step needs action and expectedResult.")] string stepsJson,
        CancellationToken cancellationToken = default)
    {
        var steps = ParseSteps(stepsJson)
            .Select(s => new TestCaseStepInput
            {
                Action = s.Action,
                ExpectedResult = s.ExpectedResult
            });

        var result = await _adoService.UpdateTestCaseStepsAsync(testCaseId, steps, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(result);
    }

    [McpServerTool(Name = "azure_devops_link_test_case_to_story")]
    [Description("Link an existing test case to a story / PBI using the Parent relationship used by ReadySave test plans.")]
    public async Task<string> LinkTestCaseToStory(
        [Description("Existing test case work item ID")] int testCaseId,
        [Description("Parent story / PBI work item ID")] int storyId,
        CancellationToken cancellationToken = default)
    {
        await _adoService.LinkTestCaseToStoryAsync(testCaseId, storyId, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(new
        {
            testCaseId,
            storyId,
            linked = true
        });
    }

    [McpServerTool(Name = "azure_devops_add_work_item_comment")]
    [Description("Add a discussion comment on a work item (story / PBI). Use for QA test-user notes after publishing test cases. Prefer username + scenario description; do not include passwords or SSNs.")]
    public async Task<string> AddWorkItemComment(
        [Description("Work item ID to comment on")] int workItemId,
        [Description("Comment text (markdown supported when Comments API is available)")] string text,
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _adoService.AddWorkItemCommentAsync(project, workItemId, text, cancellationToken);
        return ResponseHelper.SerializeAndTruncate(result);
    }

    [McpServerTool(Name = "azure_devops_add_test_case_to_suite")]
    [Description("Add an existing test case to a test suite with a named configuration.")]
    public async Task<string> AddTestCaseToSuite(
        [Description("Test plan ID")] int testPlanId,
        [Description("Test suite ID")] int testSuiteId,
        [Description("Existing test case work item ID")] int testCaseId,
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        [Description("Test configuration name. Defaults to Chrome.")] string? configurationName = null,
        CancellationToken cancellationToken = default)
    {
        await _adoService.AddTestCaseToSuiteAsync(
            project,
            testPlanId,
            testSuiteId,
            testCaseId,
            configurationName ?? "Chrome",
            cancellationToken);

        return ResponseHelper.SerializeAndTruncate(new
        {
            testPlanId,
            testSuiteId,
            testCaseId,
            configurationName = configurationName ?? "Chrome",
            added = true
        });
    }

    [McpServerTool(Name = "azure_devops_create_test_suite")]
    [Description("Create a static test suite under a parent suite in an existing test plan.")]
    public async Task<string> CreateTestSuite(
        [Description("Name of the new test suite")] string name,
        [Description("Test plan ID")] int testPlanId,
        [Description("Parent suite ID")] int parentSuiteId,
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        [Description("Suite type. Defaults to staticTestSuite.")] string? suiteType = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _adoService.CreateTestSuiteAsync(project, new Models.CreateTestSuiteRequest
        {
            Name = name,
            TestPlanId = testPlanId,
            ParentSuiteId = parentSuiteId,
            SuiteType = suiteType ?? "staticTestSuite"
        }, cancellationToken);

        return ResponseHelper.SerializeAndTruncate(result);
    }

    [McpServerTool(Name = "azure_devops_publish_test_cases_for_story")]
    [Description("Publish drafted test cases for a story: resolve or create a target suite, create test cases with steps, link them to the story, and add them to the suite.")]
    public async Task<string> PublishTestCasesForStory(
        [Description("Story / PBI work item ID")] int storyId,
        [Description("Test plan ID")] int testPlanId,
        [Description("Parent suite ID under which the target suite lives or will be created")] int parentSuiteId,
        [Description("JSON array of test case objects with title, optional tags, and steps")] string testCasesJson,
        [Description("Existing target suite ID. Use this when the suite already exists.")] int? testSuiteId = null,
        [Description("Target suite name. Used when testSuiteId is omitted; creates the suite if missing.")] string? suiteName = null,
        [Description("Create the target suite when suiteName is provided and not found. Defaults to true.")] bool? createSuiteIfMissing = null,
        [Description("Project name. Uses AZURE_DEVOPS_PROJECT when omitted.")] string? project = null,
        [Description("Test configuration name. Defaults to Chrome.")] string? configurationName = null,
        [Description("Initial test case state. Defaults to Design.")] string? state = null,
        CancellationToken cancellationToken = default)
    {
        var testCases = JsonSerializer.Deserialize<List<Models.CreateTestCaseBatchItem>>(
            testCasesJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new ArgumentException("testCasesJson must be a JSON array of test case objects.");

        if (testCases.Count == 0)
            throw new ArgumentException("testCasesJson must include at least one test case.");

        var result = await _adoService.PublishTestCasesForStoryAsync(project, new Models.PublishTestCasesForStoryRequest
        {
            StoryId = storyId,
            TestPlanId = testPlanId,
            ParentSuiteId = parentSuiteId,
            TestSuiteId = testSuiteId,
            SuiteName = suiteName,
            CreateSuiteIfMissing = createSuiteIfMissing ?? true,
            ConfigurationName = configurationName,
            State = state,
            TestCases = testCases
        }, cancellationToken);

        return ResponseHelper.SerializeAndTruncate(result);
    }

    private static List<TestCaseStepDefinition> ParseSteps(string stepsJson)
    {
        var steps = JsonSerializer.Deserialize<List<TestCaseStepDefinition>>(
            stepsJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (steps == null || steps.Count == 0)
            throw new ArgumentException("stepsJson must be a non-empty JSON array of step objects.");

        return steps;
    }

    private static async Task<string> ReadJsonInputAsync(string batchJsonOrFilePath)
    {
        if (File.Exists(batchJsonOrFilePath))
            return await File.ReadAllTextAsync(batchJsonOrFilePath);

        return batchJsonOrFilePath;
    }
}
