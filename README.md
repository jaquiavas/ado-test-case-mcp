# Azure DevOps Test Case MCP

Create Azure DevOps **Test Cases** from Cursor — with steps, story links, and suite placement.

Built for ReadySave QA: pull a story's acceptance criteria, draft test cases, and publish them into the right test suite.

---

## Quick start (for QA)

You do **not** need to be technical. After cloning this repo:

1. Open the repo folder in **Cursor**
2. Paste this into chat:

   > **Set up ado-test-case-mcp for me. Build it, add it to my mcp.json, and use my existing Azure DevOps token if I already have azure-devops configured.**

3. When the agent finishes, **restart Cursor** (fully quit and reopen)
4. Try it:

   > **Create test cases for story 823803**

**Full setup details:** [SETUP.md](SETUP.md) (written for Cursor agents to follow step by step)

**Agent note:** When helping with setup, read [AGENTS.md](AGENTS.md) and follow [SETUP.md](SETUP.md).

---

## What it does

- Creates test cases with **Action / Expected Result** steps (ADO-compatible format)
- Links test cases to stories / PBIs (Parent link)
- Adds test cases to test suites with a configuration (e.g. Chrome)
- Pulls acceptance criteria from a story and publishes a full batch

Works alongside the read-focused `ado-mcp` server, or on its own.

---

## Prerequisites

| Requirement | Details |
|---|---|
| Windows | Setup guide targets `win-x64` |
| [.NET 10 SDK](https://dotnet.microsoft.com/download) | Required to build the exe (not stored in git) |
| Cursor | MCP host |
| Azure DevOps PAT | Work Items + Test Management (Read & Write) |

See [SETUP.md](SETUP.md) for PAT creation steps.

---

## Build (manual, if needed)

```powershell
dotnet publish src/AdoTestCaseMcp/AdoTestCaseMcp.csproj -c Release -r win-x64 -o publish
```

Output: `publish/AdoTestCaseMcp.exe`

---

## Cursor MCP config (reference)

The agent will add this to `~/.cursor/mcp.json` (Windows: `C:\Users\<you>\.cursor\mcp.json`):

```json
"azure-devops-test-cases": {
  "command": "C:\\path\\to\\ado-test-case-mcp\\publish\\AdoTestCaseMcp.exe",
  "args": [],
  "env": {
    "AZURE_DEVOPS_ORG_URL": "https://tfs.ascensus.com/tfs/PSG",
    "AZURE_DEVOPS_TOKEN": "your-pat-here",
    "AZURE_DEVOPS_PROJECT": "Portfolio"
  }
}
```

Use your **actual clone path** and **double backslashes** on Windows. Do not commit your PAT.

---

## Cursor skill (test case drafting)

The repo includes [`.cursor/skills/ado-test-case-planning/SKILL.md`](.cursor/skills/ado-test-case-planning/SKILL.md). It teaches agents how to:

1. Pull acceptance criteria from a story
2. Optionally enrich from **SharePoint** (content pages + QA test users) and **Figma** (mockups) when those MCP servers are configured
3. Split scenarios into test cases
4. Pick the right ReadySave suite
5. Publish with `azure_devops_publish_test_cases_for_story`
6. Comment on the story with recommended test users (username + scenario only)

No extra install for the skill — it is in the repo. SharePoint and Figma are optional companion MCPs; without them, drafting still works from acceptance criteria alone.

---

## Available tools

### Read / discovery

| Tool | Description |
|---|---|
| `azure_devops_get_story_for_test_planning` | Story title, description, acceptance criteria, area, iteration, tags |
| `azure_devops_test_plans` | List test plans (optional name filter) |
| `azure_devops_test_suites` | List suites in a test plan |
| `azure_devops_test_configurations` | List configurations (Chrome, Android, iOS, etc.) |

### Write / publish

| Tool | Description |
|---|---|
| `azure_devops_create_test_case` | Create one test case with steps and optional suite placement |
| `azure_devops_create_test_cases_batch` | Create many test cases from JSON or a file path |
| `azure_devops_create_test_suite` | Create a static suite under a parent suite |
| `azure_devops_publish_test_cases_for_story` | Full workflow: suite + cases + story links |
| `azure_devops_update_test_case_steps` | Replace steps on an existing test case |
| `azure_devops_link_test_case_to_story` | Link a test case to a story |
| `azure_devops_add_test_case_to_suite` | Add an existing test case to a suite |
| `azure_devops_add_work_item_comment` | Add a discussion comment on a story (e.g. recommended QA test users) |

---

## Story workflow (example)

```
1. azure_devops_get_story_for_test_planning(storyId=823803)
2. Optional: SharePoint content + QA test users; Figma screenshot from story links
3. azure_devops_test_suites(testPlanId=228291)
4. Draft test cases from acceptance criteria (+ enrichment)
5. azure_devops_publish_test_cases_for_story(
     storyId=823803,
     testPlanId=228291,
     parentSuiteId=818760,
     testSuiteId=818764,
     testCasesJson="[{ title, tags, steps }, ...]"
   )
6. azure_devops_add_work_item_comment(workItemId=823803, text="## Recommended QA test users ...")
```

Example JSON: [`examples/publish-for-story-test-cases.json`](examples/publish-for-story-test-cases.json)

---

## ReadySave conventions

- Test plan: **ReadySave Mobile App** (228291)
- Default configuration: **Chrome** (ID 22)
- Story link: Parent (`Hierarchy-Reverse`)
- Initial state: **Design**

---

## Troubleshooting

### Steps look empty in Azure DevOps Test Plans

Test case steps must be stored with **HTML-encoded** tags inside each `parameterizedString`
(`&lt;DIV&gt;&lt;P&gt;...&lt;/P&gt;&lt;/DIV&gt;`), not raw `<DIV><P>...</P></DIV>`.
This server handles that encoding automatically when you create or update test cases.

After pulling a fix for step encoding, rebuild and restart Cursor:

```powershell
dotnet publish src/AdoTestCaseMcp/AdoTestCaseMcp.csproj -c Release -r win-x64 -o publish
```

---

## Limitations

- Does not create top-level test plans
- Static test suites only
- Uses Parent links (not formal Tested By links)

---

## License

MIT
