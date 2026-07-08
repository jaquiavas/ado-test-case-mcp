# Agent instructions

When the user asks to **set up**, **install**, or **configure** this MCP server in Cursor, follow **[SETUP.md](SETUP.md)** step by step.

Do not ask the user to run terminal commands manually unless a step fails or they prefer to. The agent should perform the setup (build, edit `mcp.json`, verify) on the user's machine.

## Trigger phrases

- "Set up ado-test-case-mcp for me"
- "Install the test case MCP"
- "Add this to my Cursor MCP config"
- "Help me get this working in Cursor"

## After setup

- Tell the user to **restart Cursor** (fully quit and reopen).
- Optionally run the smoke test in SETUP.md Step 8.
- For creating test cases from stories, use the skill at `.cursor/skills/ado-test-case-planning/SKILL.md`.

## Important

- Never commit or paste the user's PAT into the repo.
- Always use **absolute paths** with escaped backslashes in `mcp.json` on Windows.
- The `publish/` folder is not in git — you must run `dotnet publish` after clone.
