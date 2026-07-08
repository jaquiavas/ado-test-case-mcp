---
name: ado-test-case-planning
description: >-
  Draft Azure DevOps test cases from story acceptance criteria and publish them
  into ReadySave test suites using the azure-devops-test-cases MCP server.
  Use when the user gives a story/PBI number, asks to create test cases from
  acceptance criteria, plan tests for a story, or publish cases into a suite.
---

# ADO Test Case Planning

Turn a story number into ReadySave test cases with steps, story links, and suite placement.

## Prerequisites

- `azure-devops-test-cases` MCP server configured (see repo README)
- Story / PBI work item ID from the user

## End-to-end workflow

1. **Pull story context** — call `azure_devops_get_story_for_test_planning` with the story ID
2. **Discover suite placement** — call `azure_devops_test_plans` (filter `ReadySave`) and `azure_devops_test_suites` for the target plan
3. **Draft test cases** — split acceptance criteria into discrete test cases (see rules below)
4. **Show draft to user** — present titles, tags, and steps before publishing unless the user asked to publish immediately
5. **Publish** — call `azure_devops_publish_test_cases_for_story` with the drafted JSON array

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
      "action": "Log in as an RMD-eligible participant.",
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
- Keep steps atomic — one action per step when possible
- Do not put HTML in steps; plain text only

### Tags

Include per-case tags with:
- Release tag when known (from story tags or iteration)
- Feature area tag (e.g. `RMD`, `Withdrawals`)
- Traceability ID: `TC-<FEATURE>-<NN>` (e.g. `TC-RMD-POP-01`)

Story-level tags are merged automatically at publish time.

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

1. Read story title, description, and acceptance criteria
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
2. `azure_devops_test_suites(testPlanId=228291)` — confirm RMD suite placement
3. Draft 5–8 test cases from acceptance criteria scenarios
4. Show draft table to user
5. On approval: `azure_devops_publish_test_cases_for_story(...)` with `testSuiteId=818764`

## Checklist before publishing

- [ ] Every acceptance-criteria scenario has a test case
- [ ] Each test case has at least one step with action + expectedResult
- [ ] Tags include release, feature, and TC-* traceability ID
- [ ] Target suite exists or user approved creating one
- [ ] No duplicate titles against existing suite cases (check nearby cases if unsure)

## What this skill does NOT cover

- Creating top-level test plans (deferred — use existing ReadySave plan)
- Formal `Tested By` links (ReadySave uses Parent links instead)
- Test execution or result recording
