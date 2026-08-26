# Setup guide (for QA and Cursor agents)

This document is written so a **Cursor agent can set everything up** after you clone the repo. QA teammates do not need to run commands by hand unless something fails.

## What you need before starting

| Requirement | Notes |
|---|---|
| **Windows PC** | Setup targets `win-x64`. Mac/Linux need a different publish runtime (ask your team lead). |
| **Cursor** | [cursor.com](https://cursor.com) installed |
| **.NET 10 SDK** | [Download .NET](https://dotnet.microsoft.com/download) — run `dotnet --version` and confirm it shows 10.x |
| **Azure DevOps PAT** | Personal Access Token with **Work Items (Read & Write)** and **Test Management (Read & Write)** |

### Create a PAT (one time)

1. Open Azure DevOps → your profile (top right) → **Personal access tokens**
2. **New Token**
3. Scopes: enable **Work Items (Read & Write)** and **Test Management (Read & Write)**
4. Copy the token — you will not see it again

**Keep your PAT private.** Do not commit it to git or share it in chat logs.

---

## For QA: the easy path

After cloning this repo, open it in Cursor and say:

> **Set up ado-test-case-mcp for me. Build it, add it to my mcp.json, and use my existing Azure DevOps token if I already have azure-devops configured.**

The agent will follow the steps below. When it finishes, **restart Cursor** (File → Exit, then reopen).

Then try:

> **Create test cases for story 823803**

---

## Agent setup playbook

Follow these steps in order. Use the repo root as `{REPO_ROOT}` (the folder that contains this file).

### Step 1 — Confirm prerequisites

```powershell
dotnet --version
```

- If `dotnet` is not found, tell the user to install .NET 10 SDK and retry.
- If version is below 10, tell the user to upgrade.

### Step 2 — Build the MCP server

The executable is **not** stored in git. Build it locally:

```powershell
dotnet publish "{REPO_ROOT}\src\AdoTestCaseMcp\AdoTestCaseMcp.csproj" -c Release -r win-x64 -o "{REPO_ROOT}\publish"
```

Confirm the file exists:

```powershell
Test-Path "{REPO_ROOT}\publish\AdoTestCaseMcp.exe"
```

Must return `True`.

### Step 3 — Locate Cursor MCP config

| OS | Path |
|---|---|
| Windows | `C:\Users\<username>\.cursor\mcp.json` |
| macOS / Linux | `~/.cursor/mcp.json` |

- If the file **does not exist**, create it with `{ "mcpServers": {} }`.
- If it exists, read it and **merge** — do not delete other servers.

### Step 4 — Resolve Azure DevOps credentials

Use these defaults for ReadySave / Ascensus:

| Setting | Value |
|---|---|
| `AZURE_DEVOPS_ORG_URL` | `https://tfs.ascensus.com/tfs/PSG` |
| `AZURE_DEVOPS_PROJECT` | `Portfolio` |

For `AZURE_DEVOPS_TOKEN`:

1. If `mcp.json` already has an `azure-devops` (or similar) server with a token, **reuse that token**.
2. Otherwise, ask the user to paste their PAT once. Do not store it anywhere except `mcp.json`.

### Step 5 — Add the MCP server entry

Add or update the `azure-devops-test-cases` entry. Use the **absolute path** to the exe from Step 2.

**Windows example** (replace `YourName` and use the real clone path):

```json
"azure-devops-test-cases": {
  "command": "C:\\Users\\YourName\\Projects\\ado-test-case-mcp\\publish\\AdoTestCaseMcp.exe",
  "args": [],
  "env": {
    "AZURE_DEVOPS_ORG_URL": "https://tfs.ascensus.com/tfs/PSG",
    "AZURE_DEVOPS_TOKEN": "<user-pat-here>",
    "AZURE_DEVOPS_PROJECT": "Portfolio"
  }
}
```

Rules:

- Use **double backslashes** (`\\`) in JSON paths on Windows.
- Keep existing `mcpServers` entries intact.
- Validate JSON after editing (no trailing commas).

### Step 6 — Optional: companion MCP servers

This repo can work **on its own** for test case creation. Many teams also use:

- The separate `azure-devops` read server for browsing work items
- **SharePoint** MCP — content/spec pages and `Test data for {FEATURE} - QA` users during drafting
- **Figma** MCP — mockups linked from the story description

If those are already in `mcp.json`, leave them as-is. Do not require them for setup. Story comments for recommended test users use the existing **Work Items (Read & Write)** PAT scope (no new scopes).

### Step 7 — Tell the user to restart Cursor

MCP servers load only on startup. The user must **fully quit and reopen Cursor**.

### Step 8 — Smoke test (agent)

After restart, verify the server loaded and can read ADO:

1. Call `azure_devops_get_story_for_test_planning` with `storyId: 823803` — expect title and acceptance criteria.
2. Call `azure_devops_test_plans` with `nameContains: "ReadySave"` — expect plan ID `228291`.

**Do not create test cases in ADO during setup** unless the user explicitly asks to test publishing.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| MCP server not listed in Cursor | Restart Cursor; check `mcp.json` path and JSON syntax |
| `dotnet` not recognized | Install .NET 10 SDK, reopen terminal |
| `AdoTestCaseMcp.exe` not found | Re-run Step 2 publish command |
| 401 / authentication errors | PAT expired or missing scopes — create a new token |
| 403 / permission errors | PAT needs Work Items + Test Management Read & Write |
| Wrong project errors | Set `AZURE_DEVOPS_PROJECT` to `Portfolio` |
| Path errors on Windows | Use absolute path with `\\` in `mcp.json` |

---

## Using the tool after setup

### Create test cases from a story

In Cursor chat:

> Create test cases for story **&lt;story-id&gt;**

The agent should use the skill at `.cursor/skills/ado-test-case-planning/SKILL.md`.

### ReadySave defaults (for reference)

| Item | ID |
|---|---|
| Test plan: ReadySave Mobile App | 228291 |
| RMD parent suite | 818760 |
| Withdrawals landing suite | 818764 |
| Default test configuration | Chrome |

---

## Updating after `git pull`

If you pull new code from git, rebuild:

```powershell
dotnet publish "{REPO_ROOT}\src\AdoTestCaseMcp\AdoTestCaseMcp.csproj" -c Release -r win-x64 -o "{REPO_ROOT}\publish"
```

Then restart Cursor. No `mcp.json` changes needed unless the repo was moved.
