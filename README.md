# Azure DevOps Test Case MCP

Companion MCP server for QA teams using Cursor. It creates Azure DevOps **Test Cases** with:

- Action / Expected Result steps in the format ADO Test Plans expect
- Parent links to stories / PBIs
- Optional placement into a test suite with a named configuration such as `Chrome`

Use this alongside your existing read-focused `ado-mcp` server, or on its own if you only need test-case authoring.

## Why this exists

The base Azure DevOps MCP server can read test plans and suites, but it does not create test cases with steps or add them to suites. This plugin fills that gap using the same ADO REST patterns we validated for ReadySave.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Azure DevOps Personal Access Token with:
  - **Work Items**: Read & Write
  - **Test Management**: Read & Write

## Configuration

Set these environment variables:

| Variable | Required | Description |
|---|---|---|
| `AZURE_DEVOPS_ORG_URL` | Yes | Organization or collection URL, for example `https://tfs.ascensus.com/tfs/PSG` |
| `AZURE_DEVOPS_TOKEN` | Yes | Personal Access Token |
| `AZURE_DEVOPS_PROJECT` | No | Default project when a tool omits `project` |

Do not commit your PAT to source control.

## Build

```bash
dotnet build src/AdoTestCaseMcp/AdoTestCaseMcp.csproj
dotnet publish src/AdoTestCaseMcp/AdoTestCaseMcp.csproj -c Release -r win-x64
```

## Cursor MCP setup

Add this server next to your existing Azure DevOps MCP entry in `~/.cursor/mcp.json`:

```json
{
  "mcpServers": {
    "azure-devops": {
      "command": "C:\\path\\to\\AdoMcp.exe",
      "env": {
        "AZURE_DEVOPS_ORG_URL": "https://tfs.ascensus.com/tfs/PSG",
        "AZURE_DEVOPS_TOKEN": "your-pat-here",
        "AZURE_DEVOPS_PROJECT": "Portfolio"
      }
    },
    "azure-devops-test-cases": {
      "command": "C:\\path\\to\\AdoTestCaseMcp.exe",
      "env": {
        "AZURE_DEVOPS_ORG_URL": "https://tfs.ascensus.com/tfs/PSG",
        "AZURE_DEVOPS_TOKEN": "your-pat-here",
        "AZURE_DEVOPS_PROJECT": "Portfolio"
      }
    }
  }
}
```

Restart Cursor after updating MCP settings.

## Available tools

| Tool | Description |
|---|---|
| `azure_devops_test_configurations` | List test configurations such as Chrome, Android, iOS |
| `azure_devops_create_test_case` | Create one test case with steps, story link, and optional suite placement |
| `azure_devops_create_test_cases_batch` | Create many test cases from JSON text or a JSON file path |
| `azure_devops_update_test_case_steps` | Replace steps on an existing test case |
| `azure_devops_link_test_case_to_story` | Link an existing test case to a story / PBI |
| `azure_devops_add_test_case_to_suite` | Add an existing test case to a suite with a configuration |

## Single test case example

Ask Cursor to call `azure_devops_create_test_case` with:

```json
{
  "title": "RMD info icon displays next to heading",
  "project": "Portfolio",
  "storyId": 823803,
  "testPlanId": 228291,
  "testSuiteId": 818764,
  "configurationName": "Chrome",
  "areaPath": "Portfolio\\Team Champagne",
  "iterationPath": "Portfolio\\Team Champagne\\Mobile App Sprint 168",
  "state": "Design",
  "tags": "Release 1.19.0; RMD; TC-RMD-POP-01",
  "stepsJson": "[{\"action\":\"Log in as an RMD-eligible participant.\",\"expectedResult\":\"User is authenticated.\"},{\"action\":\"Navigate to More -> Withdrawals.\",\"expectedResult\":\"Withdrawals landing screen loads.\"}]"
}
```

## Batch JSON format

See [`examples/ready-save-rmd-popover-batch.json`](examples/ready-save-rmd-popover-batch.json).

```json
{
  "project": "Portfolio",
  "storyId": 823803,
  "testPlanId": 228291,
  "testSuiteId": 818764,
  "configurationName": "Chrome",
  "areaPath": "Portfolio\\Team Champagne",
  "iterationPath": "Portfolio\\Team Champagne\\Mobile App Sprint 168",
  "state": "Design",
  "testCases": [
    {
      "title": "Example test case",
      "tags": "RMD; TC-EXAMPLE-01",
      "steps": [
        {
          "action": "Perform an action.",
          "expectedResult": "Observe the expected result."
        }
      ]
    }
  ]
}
```

Pass either the JSON string or an absolute file path to `azure_devops_create_test_cases_batch`.

## ReadySave conventions

This plugin follows the ReadySave QA patterns we validated:

- Steps are stored as ADO `ValidateStep` rows with encoded HTML in `Microsoft.VSTS.TCM.Steps`
- Story traceability uses the `Parent` link (`Hierarchy-Reverse`) on the test case
- Suite membership uses `POST /testplan/Plans/{planId}/Suites/{suiteId}/TestCase` with a `configurationId`

## Suggested QA workflow in Cursor

1. Use your existing `azure-devops` MCP tools to read the story, suites, and nearby test cases.
2. Draft test cases in chat or in a JSON file under `examples/`.
3. Use `azure_devops_create_test_case` or `azure_devops_create_test_cases_batch` to publish them.
4. Open the target suite in ADO and confirm steps and story links render correctly.

## Limitations

- v0.1 focuses on static test suites and standard Test Case work items
- Does not yet create test plans or suites
- Does not add formal `Tested By` links; it uses the Parent link pattern already used in ReadySave suites

## License

MIT
