# Azure DevOps Test Case MCP

Companion MCP server for QA teams using Cursor. It creates Azure DevOps **Test Cases** with:

- Action / Expected Result steps in the format ADO Test Plans expect
- Parent links to stories / PBIs
- Optional placement into a test suite with a named configuration such as `Chrome`
- Story-driven test planning: pull acceptance criteria, draft cases, publish into suites

Use this alongside your existing read-focused `ado-mcp` server, or on its own.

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
dotnet publish src/AdoTestCaseMcp/AdoTestCaseMcp.csproj -c Release -r win-x64 -o publish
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

## Cursor skill

This repo includes a project skill at [`.cursor/skills/ado-test-case-planning/SKILL.md`](.cursor/skills/ado-test-case-planning/SKILL.md) that teaches agents how to:

1. Pull a story's acceptance criteria
2. Draft test case JSON from scenarios
3. Pick or create the right suite
4. Publish cases with `azure_devops_publish_test_cases_for_story`

Copy the `.cursor/skills/` folder into your project, or reference it from this repo.

## Available tools

### Read / discovery

| Tool | Description |
|---|---|
| `azure_devops_get_story_for_test_planning` | Get story title, description, acceptance criteria, area, iteration, tags |
| `azure_devops_test_plans` | List test plans, optionally filter by name |
| `azure_devops_test_suites` | List all suites in a test plan with parent relationships |
| `azure_devops_test_configurations` | List test configurations such as Chrome, Android, iOS |

### Write / publish

| Tool | Description |
|---|---|
| `azure_devops_create_test_case` | Create one test case with steps, story link, and optional suite placement |
| `azure_devops_create_test_cases_batch` | Create many test cases from JSON text or a JSON file path |
| `azure_devops_create_test_suite` | Create a static test suite under a parent suite |
| `azure_devops_publish_test_cases_for_story` | Orchestrated publish: resolve/create suite, create cases, link to story, add to suite |
| `azure_devops_update_test_case_steps` | Replace steps on an existing test case |
| `azure_devops_link_test_case_to_story` | Link an existing test case to a story / PBI |
| `azure_devops_add_test_case_to_suite` | Add an existing test case to a suite with a configuration |

## Story-driven workflow

The fastest path from story number to published test cases:

```
1. azure_devops_get_story_for_test_planning(storyId=823803)
2. azure_devops_test_suites(testPlanId=228291)          # find target suite
3. Draft test case JSON from acceptance criteria           # see skill for rules
4. azure_devops_publish_test_cases_for_story(
     storyId=823803,
     testPlanId=228291,
     parentSuiteId=818760,
     testSuiteId=818764,                                  # or suiteName to create
     testCasesJson="[{ title, tags, steps }, ...]"
   )
```

See [`examples/publish-for-story-test-cases.json`](examples/publish-for-story-test-cases.json) for the `testCasesJson` array format.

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
- Default test plan: ReadySave Mobile App (228291)
- Default configuration: Chrome (ID 22)

## Limitations

- Does not create top-level test plans (use existing plans)
- Creates static test suites only (not requirement-based or query-based suites)
- Does not add formal `Tested By` links; it uses the Parent link pattern already used in ReadySave suites

## License

MIT
