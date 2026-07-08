using System.Text.Json.Serialization;

namespace AdoTestCaseMcp.Models;

public record JsonPatchOperation(
    [property: JsonPropertyName("op")] string Op,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("value")] object? Value
);

public record AdoWorkItem(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("rev")] int Rev,
    [property: JsonPropertyName("fields")] Dictionary<string, object>? Fields,
    [property: JsonPropertyName("url")] string? Url
);

public record AdoWorkItemRelation(
    [property: JsonPropertyName("rel")] string? Rel,
    [property: JsonPropertyName("url")] string? Url
);

public record AdoWorkItemWithRelations(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("rev")] int Rev,
    [property: JsonPropertyName("relations")] AdoWorkItemRelation[]? Relations
);

public record AdoTestConfiguration(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string? Name
);

public record AdoTestConfigurationListResponse(
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("value")] AdoTestConfiguration[] Value
);

public record AdoTestCaseAddResult(
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("value")] object[]? Value
);

public record CreateTestCaseRequest
{
    public string Title { get; set; } = string.Empty;
    public int? StoryId { get; set; }
    public int? TestPlanId { get; set; }
    public int? TestSuiteId { get; set; }
    public string? ConfigurationName { get; set; }
    public string? AreaPath { get; set; }
    public string? IterationPath { get; set; }
    public string? State { get; set; }
    public string? Tags { get; set; }
    public List<TestCaseStepDefinition> Steps { get; set; } = [];
}

public record TestCaseStepDefinition
{
    public string Action { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
}

public record CreateTestCasesBatchRequest
{
    public string? Project { get; set; }
    public int? StoryId { get; set; }
    public int? TestPlanId { get; set; }
    public int? TestSuiteId { get; set; }
    public string? ConfigurationName { get; set; }
    public string? AreaPath { get; set; }
    public string? IterationPath { get; set; }
    public string? State { get; set; }
    public List<CreateTestCaseBatchItem> TestCases { get; set; } = [];
}

public record CreateTestCaseBatchItem
{
    public string Title { get; set; } = string.Empty;
    public string? Tags { get; set; }
    public int? StoryId { get; set; }
    public List<TestCaseStepDefinition> Steps { get; set; } = [];
}

public record CreateTestCaseResult
{
    public int TestCaseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? StoryId { get; set; }
    public int? TestPlanId { get; set; }
    public int? TestSuiteId { get; set; }
    public string? ConfigurationName { get; set; }
    public int StepCount { get; set; }
    public string Url { get; set; } = string.Empty;
}
