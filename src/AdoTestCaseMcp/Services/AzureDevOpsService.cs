using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AdoTestCaseMcp.Configuration;
using AdoTestCaseMcp.Helpers;
using AdoTestCaseMcp.Models;

namespace AdoTestCaseMcp.Services;

public class AzureDevOpsService
{
    private readonly HttpClient _httpClient;
    private readonly AdoConfiguration _config;
    private const string ApiVersion = "7.1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public AzureDevOpsService(HttpClient httpClient, AdoConfiguration config)
    {
        _httpClient = httpClient;
        _config = config;
        _httpClient.BaseAddress = new Uri(config.OrganizationUrl.TrimEnd('/') + "/");
        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{config.PersonalAccessToken}"));
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public string BuildWorkItemUrl(int workItemId) =>
        $"{_config.OrganizationUrl.TrimEnd('/')}/_apis/wit/workitems/{workItemId}";

    private string ResolveProject(string? project)
    {
        var resolved = project ?? _config.DefaultProject;
        if (string.IsNullOrWhiteSpace(resolved))
            throw new InvalidOperationException("Project must be specified either as a parameter or in AZURE_DEVOPS_PROJECT.");
        return resolved;
    }

    private string BuildUrl(string path, Dictionary<string, string>? queryParams = null)
    {
        var builder = new StringBuilder(path);
        var hasQuery = path.Contains('?');
        queryParams ??= new Dictionary<string, string>();
        if (!queryParams.ContainsKey("api-version"))
            queryParams["api-version"] = ApiVersion;

        foreach (var param in queryParams)
        {
            builder.Append(hasQuery ? '&' : '?');
            builder.Append($"{Uri.EscapeDataString(param.Key)}={Uri.EscapeDataString(param.Value)}");
            hasQuery = true;
        }

        return builder.ToString();
    }

    public async Task<AdoTestConfiguration[]> GetTestConfigurationsAsync(string? project, CancellationToken ct)
    {
        var resolvedProject = ResolveProject(project);
        var url = BuildUrl($"{resolvedProject}/_apis/testplan/configurations");
        var response = await GetAsync<AdoTestConfigurationListResponse>(url, ct);
        return response.Value;
    }

    public async Task<AdoTestConfiguration> GetTestConfigurationByNameAsync(string? project, string configurationName, CancellationToken ct)
    {
        var configs = await GetTestConfigurationsAsync(project, ct);
        var match = configs.FirstOrDefault(c =>
            string.Equals(c.Name, configurationName, StringComparison.OrdinalIgnoreCase));

        if (match == null)
            throw new InvalidOperationException($"Test configuration '{configurationName}' was not found.");

        return match;
    }

    public async Task<CreateTestCaseResult> CreateTestCaseAsync(
        string? project,
        CreateTestCaseRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Title is required.");
        if (request.Steps.Count == 0)
            throw new ArgumentException("At least one step is required.");

        var resolvedProject = ResolveProject(project);
        var stepsXml = TestCaseStepsBuilder.BuildStepsXml(
            request.Steps.Select(s => new TestCaseStepInput
            {
                Action = s.Action,
                ExpectedResult = s.ExpectedResult
            }));

        var createOps = new List<JsonPatchOperation>
        {
            new("add", "/fields/System.Title", request.Title),
            new("add", "/fields/Microsoft.VSTS.TCM.Steps", stepsXml)
        };

        AddOptionalField(createOps, "/fields/System.AreaPath", request.AreaPath);
        AddOptionalField(createOps, "/fields/System.IterationPath", request.IterationPath);
        AddOptionalField(createOps, "/fields/System.State", request.State ?? "Design");
        AddOptionalField(createOps, "/fields/System.Tags", request.Tags);

        var created = await CreateWorkItemAsync(resolvedProject, "Test Case", createOps.ToArray(), ct);

        if (request.StoryId.HasValue)
            await LinkTestCaseToStoryAsync(created.Id, request.StoryId.Value, ct);

        if (request.TestPlanId.HasValue && request.TestSuiteId.HasValue)
        {
            var configurationName = request.ConfigurationName ?? "Chrome";
            await AddTestCaseToSuiteAsync(
                resolvedProject,
                request.TestPlanId.Value,
                request.TestSuiteId.Value,
                created.Id,
                configurationName,
                ct);
        }

        return new CreateTestCaseResult
        {
            TestCaseId = created.Id,
            Title = request.Title,
            StoryId = request.StoryId,
            TestPlanId = request.TestPlanId,
            TestSuiteId = request.TestSuiteId,
            ConfigurationName = request.ConfigurationName ?? "Chrome",
            StepCount = request.Steps.Count,
            Url = created.Url ?? BuildWorkItemUrl(created.Id)
        };
    }

    public async Task<CreateTestCaseResult> UpdateTestCaseStepsAsync(
        int testCaseId,
        IEnumerable<TestCaseStepInput> steps,
        CancellationToken ct)
    {
        var stepsXml = TestCaseStepsBuilder.BuildStepsXml(steps);
        var operations = new[]
        {
            new JsonPatchOperation("replace", "/fields/Microsoft.VSTS.TCM.Steps", stepsXml)
        };

        var updated = await UpdateWorkItemAsync(testCaseId, operations, ct);
        return new CreateTestCaseResult
        {
            TestCaseId = updated.Id,
            Title = updated.Fields?.GetValueOrDefault("System.Title")?.ToString() ?? string.Empty,
            StepCount = steps.Count(),
            Url = updated.Url ?? BuildWorkItemUrl(updated.Id)
        };
    }

    public async Task LinkTestCaseToStoryAsync(int testCaseId, int storyId, CancellationToken ct)
    {
        var workItem = await GetWorkItemRelationsAsync(testCaseId, ct);
        var storyUrl = BuildWorkItemUrl(storyId);

        if (workItem.Relations?.Any(r => string.Equals(r.Url, storyUrl, StringComparison.OrdinalIgnoreCase)) == true)
            return;

        var operations = new[]
        {
            new JsonPatchOperation("add", "/relations/-", new
            {
                rel = "System.LinkTypes.Hierarchy-Reverse",
                url = storyUrl,
                attributes = new { comment = $"Linked to story {storyId}" }
            })
        };

        await UpdateWorkItemAsync(testCaseId, operations, ct);
    }

    public async Task<AddWorkItemCommentResult> AddWorkItemCommentAsync(
        string? project,
        int workItemId,
        string text,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Comment text is required.");

        var resolvedProject = ResolveProject(project);

        try
        {
            var url = BuildUrl(
                $"{resolvedProject}/_apis/wit/workItems/{workItemId}/comments",
                new Dictionary<string, string>
                {
                    ["format"] = "markdown",
                    ["api-version"] = "7.1-preview.4"
                });

            var comment = await PostAsync<AdoWorkItemCommentResponse>(url, new { text }, ct);
            return new AddWorkItemCommentResult
            {
                WorkItemId = workItemId,
                CommentId = comment.Id,
                Text = comment.Text ?? text,
                Added = true,
                Method = "comments-api",
                Url = comment.Url ?? BuildWorkItemUrl(workItemId)
            };
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains(" 404 ", StringComparison.Ordinal) ||
            ex.Message.Contains(" 501 ", StringComparison.Ordinal) ||
            ex.Message.Contains("Not Found", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("Not Implemented", StringComparison.OrdinalIgnoreCase))
        {
            // Older Azure DevOps Server / TFS: Discussion via System.History
            await UpdateWorkItemAsync(workItemId, new[]
            {
                new JsonPatchOperation("add", "/fields/System.History", text)
            }, ct);

            return new AddWorkItemCommentResult
            {
                WorkItemId = workItemId,
                Text = text,
                Added = true,
                Method = "system-history",
                Url = BuildWorkItemUrl(workItemId)
            };
        }
    }

    public async Task AddTestCaseToSuiteAsync(
        string? project,
        int testPlanId,
        int testSuiteId,
        int testCaseId,
        string configurationName,
        CancellationToken ct)
    {
        var resolvedProject = ResolveProject(project);
        var configuration = await GetTestConfigurationByNameAsync(resolvedProject, configurationName, ct);
        var url = BuildUrl($"{resolvedProject}/_apis/testplan/Plans/{testPlanId}/Suites/{testSuiteId}/TestCase");

        var body = new[]
        {
            new
            {
                workItem = new { id = testCaseId },
                pointAssignments = new[]
                {
                    new { configurationId = configuration.Id }
                }
            }
        };

        await PostAsync<AdoTestCaseAddResult>(url, body, ct);
    }

    public async Task<StoryPlanningContext> GetStoryForTestPlanningAsync(int storyId, CancellationToken ct)
    {
        var url = BuildUrl($"_apis/wit/workitems/{storyId}");
        var workItem = await GetAsync<AdoWorkItem>(url, ct);
        return MapStoryPlanningContext(workItem);
    }

    public async Task<AdoTestPlan[]> GetTestPlansAsync(string? project, string? nameContains, CancellationToken ct)
    {
        var resolvedProject = ResolveProject(project);
        var all = new List<AdoTestPlan>();
        string? continuationToken = null;

        do
        {
            var queryParams = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(continuationToken))
                queryParams["continuationToken"] = continuationToken;

            var url = BuildUrl($"{resolvedProject}/_apis/testplan/plans", queryParams);
            using var response = await _httpClient.GetAsync(url, ct);
            await EnsureSuccessAsync(response);
            var content = await response.Content.ReadAsStringAsync(ct);
            var batch = JsonSerializer.Deserialize<AdoTestPlanListResponse>(content, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize test plans response.");

            all.AddRange(batch.Value);
            continuationToken = null;
            if (response.Headers.TryGetValues("x-ms-continuationtoken", out var tokens))
                continuationToken = tokens.FirstOrDefault();
        } while (!string.IsNullOrEmpty(continuationToken));

        if (!string.IsNullOrWhiteSpace(nameContains))
        {
            all = all
                .Where(p => p.Name != null && p.Name.Contains(nameContains, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return all.ToArray();
    }

    public async Task<AdoTestSuite[]> GetTestSuitesAsync(string? project, int testPlanId, CancellationToken ct)
    {
        var resolvedProject = ResolveProject(project);
        var url = BuildUrl($"{resolvedProject}/_apis/testplan/Plans/{testPlanId}/suites");
        var response = await GetAsync<AdoTestSuiteListResponse>(url, ct);
        return response.Value;
    }

    public async Task<CreateTestSuiteResult> CreateTestSuiteAsync(
        string? project,
        CreateTestSuiteRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Suite name is required.");

        var resolvedProject = ResolveProject(project);
        var url = BuildUrl($"{resolvedProject}/_apis/testplan/Plans/{request.TestPlanId}/suites");
        var body = new
        {
            suiteType = request.SuiteType,
            name = request.Name,
            parentSuite = new { id = request.ParentSuiteId }
        };

        var created = await PostAsync<AdoTestSuite>(url, body, ct);
        return new CreateTestSuiteResult
        {
            TestSuiteId = created.Id,
            Name = created.Name ?? request.Name,
            TestPlanId = request.TestPlanId,
            ParentSuiteId = request.ParentSuiteId,
            SuiteType = request.SuiteType,
            Created = true
        };
    }

    public async Task<CreateTestSuiteResult> FindOrCreateTestSuiteAsync(
        string? project,
        int testPlanId,
        int parentSuiteId,
        string suiteName,
        bool createIfMissing,
        CancellationToken ct)
    {
        var suites = await GetTestSuitesAsync(project, testPlanId, ct);
        var existing = suites.FirstOrDefault(s =>
            string.Equals(s.Name, suiteName, StringComparison.OrdinalIgnoreCase) &&
            s.ParentSuite?.Id == parentSuiteId);

        if (existing != null)
        {
            return new CreateTestSuiteResult
            {
                TestSuiteId = existing.Id,
                Name = existing.Name ?? suiteName,
                TestPlanId = testPlanId,
                ParentSuiteId = parentSuiteId,
                SuiteType = existing.SuiteType ?? "staticTestSuite",
                Created = false
            };
        }

        if (!createIfMissing)
            throw new InvalidOperationException(
                $"Test suite '{suiteName}' was not found under parent suite {parentSuiteId}.");

        return await CreateTestSuiteAsync(project, new CreateTestSuiteRequest
        {
            Name = suiteName,
            TestPlanId = testPlanId,
            ParentSuiteId = parentSuiteId
        }, ct);
    }

    public async Task<PublishTestCasesForStoryResult> PublishTestCasesForStoryAsync(
        string? project,
        PublishTestCasesForStoryRequest request,
        CancellationToken ct)
    {
        if (request.TestCases.Count == 0)
            throw new ArgumentException("At least one test case is required.");

        var story = await GetStoryForTestPlanningAsync(request.StoryId, ct);
        var suite = await ResolveTargetSuiteAsync(project, request, ct);
        var configurationName = request.ConfigurationName ?? "Chrome";
        var results = new List<CreateTestCaseResult>();

        foreach (var testCase in request.TestCases)
        {
            var createRequest = new CreateTestCaseRequest
            {
                Title = testCase.Title,
                StoryId = testCase.StoryId ?? request.StoryId,
                TestPlanId = request.TestPlanId,
                TestSuiteId = suite.TestSuiteId,
                ConfigurationName = configurationName,
                AreaPath = story.AreaPath,
                IterationPath = story.IterationPath,
                State = request.State ?? "Design",
                Tags = BuildTestCaseTags(story, testCase.Tags),
                Steps = testCase.Steps
            };

            results.Add(await CreateTestCaseAsync(project, createRequest, ct));
        }

        return new PublishTestCasesForStoryResult
        {
            StoryId = request.StoryId,
            TestPlanId = request.TestPlanId,
            ParentSuiteId = request.ParentSuiteId,
            TestSuiteId = suite.TestSuiteId,
            TestSuiteName = suite.Name,
            SuiteCreated = suite.Created,
            Count = results.Count,
            Results = results
        };
    }

    private async Task<CreateTestSuiteResult> ResolveTargetSuiteAsync(
        string? project,
        PublishTestCasesForStoryRequest request,
        CancellationToken ct)
    {
        if (request.TestSuiteId.HasValue)
        {
            var suites = await GetTestSuitesAsync(project, request.TestPlanId, ct);
            var existing = suites.FirstOrDefault(s => s.Id == request.TestSuiteId.Value)
                ?? throw new InvalidOperationException($"Test suite {request.TestSuiteId.Value} was not found.");

            return new CreateTestSuiteResult
            {
                TestSuiteId = existing.Id,
                Name = existing.Name ?? string.Empty,
                TestPlanId = request.TestPlanId,
                ParentSuiteId = request.ParentSuiteId,
                SuiteType = existing.SuiteType ?? "staticTestSuite",
                Created = false
            };
        }

        if (string.IsNullOrWhiteSpace(request.SuiteName))
            throw new ArgumentException("Either testSuiteId or suiteName must be provided.");

        return await FindOrCreateTestSuiteAsync(
            project,
            request.TestPlanId,
            request.ParentSuiteId,
            request.SuiteName,
            request.CreateSuiteIfMissing,
            ct);
    }

    private static StoryPlanningContext MapStoryPlanningContext(AdoWorkItem workItem)
    {
        return new StoryPlanningContext
        {
            Id = workItem.Id,
            Title = GetFieldString(workItem.Fields, "System.Title") ?? string.Empty,
            Description = StripHtml(GetFieldString(workItem.Fields, "System.Description")),
            AcceptanceCriteria = StripHtml(GetFieldString(workItem.Fields, "Microsoft.VSTS.Common.AcceptanceCriteria")),
            AreaPath = GetFieldString(workItem.Fields, "System.AreaPath"),
            IterationPath = GetFieldString(workItem.Fields, "System.IterationPath"),
            Tags = GetFieldString(workItem.Fields, "System.Tags"),
            State = GetFieldString(workItem.Fields, "System.State"),
            WorkItemType = GetFieldString(workItem.Fields, "System.WorkItemType")
        };
    }

    private static string? GetFieldString(Dictionary<string, object>? fields, string fieldName)
    {
        if (fields == null || !fields.TryGetValue(fieldName, out var value) || value == null)
            return null;

        return value switch
        {
            JsonElement element when element.ValueKind == JsonValueKind.String => element.GetString(),
            JsonElement element => element.ToString(),
            _ => value.ToString()
        };
    }

    private static string? StripHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html;

        var text = Regex.Replace(html, "<br\\s*/?>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "</p\\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", string.Empty);
        text = System.Net.WebUtility.HtmlDecode(text);
        return Regex.Replace(text, "\\n{2,}", "\n").Trim();
    }

    private static string? BuildTestCaseTags(StoryPlanningContext story, string? testCaseTags)
    {
        var tags = new List<string>();
        if (!string.IsNullOrWhiteSpace(story.Tags))
            tags.AddRange(story.Tags.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        if (!string.IsNullOrWhiteSpace(testCaseTags))
            tags.AddRange(testCaseTags.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

        return tags.Count == 0 ? null : string.Join("; ", tags.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static void AddOptionalField(List<JsonPatchOperation> operations, string path, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            operations.Add(new JsonPatchOperation("add", path, value));
    }

    private async Task<AdoWorkItem> CreateWorkItemAsync(
        string project,
        string workItemType,
        JsonPatchOperation[] patchOperations,
        CancellationToken ct)
    {
        var url = BuildUrl($"{project}/_apis/wit/workitems/${workItemType}");
        return await PatchAsync<AdoWorkItem>(url, patchOperations, ct);
    }

    private async Task<AdoWorkItem> UpdateWorkItemAsync(
        int workItemId,
        JsonPatchOperation[] patchOperations,
        CancellationToken ct)
    {
        var url = BuildUrl($"_apis/wit/workitems/{workItemId}");
        return await PatchAsync<AdoWorkItem>(url, patchOperations, ct);
    }

    private async Task<AdoWorkItemWithRelations> GetWorkItemRelationsAsync(int workItemId, CancellationToken ct)
    {
        var url = BuildUrl($"_apis/wit/workitems/{workItemId}", new Dictionary<string, string>
        {
            ["$expand"] = "relations"
        });
        return await GetAsync<AdoWorkItemWithRelations>(url, ct);
    }

    private async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        var response = await _httpClient.GetAsync(url, ct);
        await EnsureSuccessAsync(response);
        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<T>(content, JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize response to {typeof(T).Name}");
    }

    private async Task<T> PostAsync<T>(string url, object body, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(url, content, ct);
        await EnsureSuccessAsync(response);
        var responseContent = await response.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<T>(responseContent, JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize response to {typeof(T).Name}");
    }

    private async Task<T> PatchAsync<T>(string url, object body, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json-patch+json");
        var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = content };
        var response = await _httpClient.SendAsync(request, ct);
        await EnsureSuccessAsync(response);
        var responseContent = await response.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<T>(responseContent, JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize response to {typeof(T).Name}");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var body = await response.Content.ReadAsStringAsync();
        throw new InvalidOperationException(
            $"Azure DevOps API request failed with {(int)response.StatusCode} {response.ReasonPhrase}: {body}");
    }
}
