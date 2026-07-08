using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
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
