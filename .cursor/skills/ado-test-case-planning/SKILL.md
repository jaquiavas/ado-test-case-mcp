---
name: ado-test-case-planning
description: >-
  Draft Azure DevOps test cases from story acceptance criteria and publish them
  into ReadySave test suites using the azure-devops-test-cases MCP server.
  Optionally enrich with SharePoint content/QA test users and Figma mockups when
  those MCP servers are available. Use when the user gives a story/PBI number,
  asks to create test cases from acceptance criteria, plan tests for a story,
  or publish cases into a suite.
---

# ADO Test Case Planning

Turn a story number into ReadySave test cases with steps, story links, and suite placement. When SharePoint and/or Figma MCP tools are available, enrich drafts with content specs, QA test users, and UI mockups.

## Prerequisites

- `azure-devops-test-cases` MCP server configured (see repo README)
- Story / PBI work item ID from the user
- **Optional:** SharePoint MCP (`sharepoint_*` tools) for content pages and QA test users
- **Optional:** Figma MCP (`get_screenshot` / `get_design_context`) for mockups linked from the story

If SharePoint or Figma tools are missing, skip those steps silently and continue with acceptance criteria only.

## End-to-end workflow

1. **Pull story context** — call `azure_devops_get_story_for_test_planning` with the story ID
2. **Optional enrichment** — SharePoint content, QA test users, and Figma (see below). Best-effort; never block drafting if enrichment fails.
3. **Discover suite placement** — call `azure_devops_test_plans` (filter `ReadySave`) and `azure_devops_test_suites` for the target plan
4. **Draft test cases** — split acceptance criteria into discrete test cases (see rules below), incorporating enrichment
5. **Show draft to user** — present titles, tags, steps, recommended test users, and which SharePoint/Figma sources were used (unless the user asked to publish immediately)
6. **Publish** — call `azure_devops_publish_test_cases_for_story` with the drafted JSON array
7. **Comment on story** — after a successful publish, post recommended test users via `azure_devops_add_work_item_comment` (see Story comment). On 401/403 or missing tool, skip and rely on users already in test case steps.

## Optional enrichment (SharePoint + Figma)

Run only when the corresponding MCP tools exist in this session.

### Extract links from the story

From `description` (and acceptance criteria if needed), collect:

- SharePoint URLs containing `sharepoint.com`
- Figma URLs containing `figma.com/design` (or `/board`, `/make`)

### SharePoint — content / spec page

1. If a SharePoint URL is in the story, call `sharepoint_get_page` with that `pageUrl`.
2. Otherwise search with `sharepoint_search` using feature and screen keywords from the story title/description (e.g. `RMD` + `Withdrawals Landing`). Prefer hits under **TeamChampagneCF** `SitePages` that look like screen content specs (not ops/OneNote guides).
3. Use approved English/Spanish copy, CTA variants, and notes to sharpen **expected results** and localization cases.

### SharePoint — QA test users

Feature-specific pages usually titled like **`Test data for {FEATURE} - QA`** (example: `Test data for RMD - QA` on TeamChampagneCF).

1. Search: `"Test data for {Feature} - QA"` or `{Feature} test data QA`.
2. Open the best match with `sharepoint_get_page`.
3. From the table, pick users whose **Scenario** matches the cases being drafted.
4. For each relevant case, put a setup step (or first action) that names **username + scenario**. Link the QA page in the draft notes shown to the user.

**Never** put passwords, SSNs, or rows marked PROD into test case steps or story comments. Username + scenario (+ link to the QA page) only.

### Figma — mockups

1. If a Figma URL is present and Figma tools exist, parse `fileKey` and `node-id` (`node-id=2500-12756` → `2500:12756`).
2. Call `get_screenshot` (and `get_design_context` when layout/copy detail is needed).
3. Use visible UI copy, layout, and states to refine actions and expected results. Do not invent screens that conflict with acceptance criteria.

## Drafting rules

### One scenario → one test case

Each distinct acceptance-criteria scenario becomes its own test case. Do not combine unrelated behaviors.

Split on:
- Separate Given/When/Then blocks
- Numbered or bulleted scenarios
- Distinct user flows (happy path vs. negative vs. localization)
- Platform or screen boundaries (e.g. landing screen vs. wizard step)

### Test case titles

- Short, outcome-focused: what is being verified
- Match ReadySave style: `"RMD info popover opens from heading icon"` not `"Test popover"`
- Avoid duplicate titles within the same batch

### Steps format

Each test case needs at least one step with `action` and `expectedResult`:

```json
{
  "title": "RMD info icon displays next to heading",
  "tags": "Release 1.19.0; RMD; TC-RMD-POP-01",
  "steps": [
    {
      "action": "Log in as uat550088154 (Eligible with start recurring RMD flow).",
      "expectedResult": "User is authenticated."
    },
    {
      "action": "Navigate to More -> Withdrawals.",
      "expectedResult": "Withdrawals landing screen loads with RMD heading visible."
    }
  ]
}
```

Step guidelines:
- **Action** = what the tester does (navigate, tap, enter data, change locale)
- **Expected Result** = observable outcome on screen or in state
- Include setup/navigation steps when the scenario is not self-contained
- When QA test users were loaded, include **username + scenario** in the login/setup step
- Keep steps atomic — one action per step when possible
- Do not put HTML in steps; plain text only
- Align expected copy with SharePoint EN/ES content when enrichment was available

### Tags

Include per-case tags with:
- Release tag when known (from story tags or iteration)
- Feature area tag (e.g. `RMD`, `Withdrawals`)
- Traceability ID: `TC-<FEATURE>-<NN>` (e.g. `TC-RMD-POP-01`)

Story-level tags are merged automatically at publish time.

## Story comment (after publish)

Call `azure_devops_add_work_item_comment` on the story with markdown similar to:

```markdown
## Recommended QA test users

- **uat550088154** — Eligible with start recurring RMD flow available
- **uat125388920** — CTA code 2 on withdrawals landing screen

Source: [Test data for RMD - QA](https://ascensus0.sharepoint.com/sites/TeamChampagneCF/SitePages/Test-data-for-RMD---QA.aspx)
```

Rules:
- Username + scenario only (no passwords/SSNs/PROD)
- Include the SharePoint QA page link when known
- If the tool is missing or returns 401/403, skip the comment and tell the user that test users are already in the published test cases

## ReadySave conventions

| Item | Value |
|------|-------|
| Test plan | ReadySave Mobile App — ID **228291** |
| Default configuration | Chrome (ID 22) |
| Initial state | Design |
| Story link | Parent (`Hierarchy-Reverse`) — handled automatically |
| Step storage | Action/Expected Result via MCP — do not hand-craft XML |

### RMD feature suite map

When the story relates to RMD withdrawals, use parent suite **818760** (RMD):

| Screen / area | Suite name | Suite ID |
|---------------|------------|----------|
| Withdrawals landing | Withdrawls landing screen | 818764 |
| Address confirmation | Address confirmation | 821213 |
| Schedule selection | RMD schedule selection | 824143 |
| Taxes and fees | Taxes and fees | 824267 |
| More screen | More Screen | 818763 |
| Dashboard state | Dashboard state | 823808 |

For other features, list suites with `azure_devops_test_suites` and pick the closest existing child suite under the relevant feature parent. Prefer reusing an existing suite over creating a new one.

### Suite selection logic

1. Read story title, description, and acceptance criteria (plus SharePoint content page if loaded)
2. Identify the screen or flow being tested
3. Match to an existing child suite under the feature parent
4. If no match exists and the user approves, pass `suiteName` to create one under the correct parent
5. If unsure, ask the user which suite to use

## Publishing

### Preferred: publish for story (orchestrated)

Use when publishing a full batch for one story:

```
azure_devops_publish_test_cases_for_story
  storyId: 823803
  testPlanId: 228291
  parentSuiteId: 818760
  testSuiteId: 818764          # existing suite — OR —
  suiteName: "New screen name" # creates if missing
  testCasesJson: "[{...}, {...}]"
```

The tool automatically:
- Pulls area/iteration from the story
- Merges story tags with per-case tags
- Creates the suite if `suiteName` is given and missing
- Creates each test case with steps
- Links each case to the story
- Adds each case to the suite with Chrome config

Then call `azure_devops_add_work_item_comment` when test users were selected.

### Alternative: create suite first, then batch

```
azure_devops_create_test_suite
  name: "New screen name"
  testPlanId: 228291
  parentSuiteId: 818760

azure_devops_create_test_cases_batch
  batchJsonOrFilePath: "<path to JSON file>"
```

Use the batch file format in `examples/ready-save-rmd-popover-batch.json`.

## Example prompt → agent flow

**User:** "Create test cases for story 823803"

1. `azure_devops_get_story_for_test_planning(storyId=823803)`
2. Extract Figma (and any SharePoint) URLs from description
3. If SharePoint MCP: search/load content page + `Test data for RMD - QA`
4. If Figma MCP: `get_screenshot` for the linked node
5. `azure_devops_test_suites(testPlanId=228291)` — confirm RMD suite placement
6. Draft 5–8 test cases from acceptance criteria + enrichment; include test users in setup steps
7. Show draft table (sources + users) to user
8. On approval: `azure_devops_publish_test_cases_for_story(...)` with `testSuiteId=818764`
9. `azure_devops_add_work_item_comment` with recommended users (or skip on auth failure)

## Checklist before publishing

- [ ] Every acceptance-criteria scenario has a test case
- [ ] Each test case has at least one step with action + expectedResult
- [ ] Tags include release, feature, and TC-* traceability ID
- [ ] Target suite exists or user approved creating one
- [ ] No duplicate titles against existing suite cases (check nearby cases if unsure)
- [ ] If SharePoint QA page was found: relevant username + scenario in setup steps (no secrets)
- [ ] If Figma was available: expected results reflect mockup where helpful

## What this skill does NOT cover

- Creating top-level test plans (deferred — use existing ReadySave plan)
- Formal `Tested By` links (ReadySave uses Parent links instead)
- Test execution or result recording
- Calling SharePoint/Figma when those MCP servers are not configured
