---
name: ado-test-case-setup
description: >-
  Install and configure the ado-test-case-mcp server in Cursor on Windows.
  Use when the user asks to set up, install, configure, or get this repo
  working in Cursor, including mcp.json and building the executable.
---

# ADO Test Case MCP — Setup

Follow **SETUP.md** at the repo root step by step.

## Your job

Perform the full setup on the user's machine. Do not hand them a list of manual steps unless something fails.

1. Check `dotnet --version` (need 10.x)
2. Run `dotnet publish` to `{repoRoot}\publish\AdoTestCaseMcp.exe`
3. Edit `~/.cursor/mcp.json` — add `azure-devops-test-cases` entry with absolute exe path
4. Reuse PAT from existing `azure-devops` server in mcp.json if present; otherwise ask user once
5. Tell user to restart Cursor
6. Optionally smoke-test read tools (story 823803, ReadySave plan) — do not publish test cases unless asked

## Defaults (ReadySave / Ascensus)

- `AZURE_DEVOPS_ORG_URL`: `https://tfs.ascensus.com/tfs/PSG`
- `AZURE_DEVOPS_PROJECT`: `Portfolio`

## Windows path rule

In `mcp.json`, use double backslashes: `C:\\Users\\Name\\Projects\\ado-test-case-mcp\\publish\\AdoTestCaseMcp.exe`

## Never

- Commit the PAT to git
- Delete other MCP servers from mcp.json
- Skip the publish step (`publish/` is not in git)
