namespace AdoTestCaseMcp.Configuration;

public class AdoConfiguration
{
    public string OrganizationUrl { get; set; } = string.Empty;
    public string PersonalAccessToken { get; set; } = string.Empty;
    public string? DefaultProject { get; set; }

    public static AdoConfiguration FromEnvironment()
    {
        var config = new AdoConfiguration
        {
            OrganizationUrl = Environment.GetEnvironmentVariable("AZURE_DEVOPS_ORG_URL")
                ?? throw new InvalidOperationException("AZURE_DEVOPS_ORG_URL environment variable is required"),
            PersonalAccessToken = Environment.GetEnvironmentVariable("AZURE_DEVOPS_TOKEN")
                ?? throw new InvalidOperationException("AZURE_DEVOPS_TOKEN environment variable is required"),
            DefaultProject = Environment.GetEnvironmentVariable("AZURE_DEVOPS_PROJECT")
        };

        config.OrganizationUrl = config.OrganizationUrl.TrimEnd('/');
        return config;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(OrganizationUrl))
            throw new InvalidOperationException("OrganizationUrl is required");
        if (string.IsNullOrWhiteSpace(PersonalAccessToken))
            throw new InvalidOperationException("PersonalAccessToken is required");
        if (!Uri.TryCreate(OrganizationUrl, UriKind.Absolute, out _))
            throw new InvalidOperationException($"OrganizationUrl '{OrganizationUrl}' is not a valid URL");
    }
}
