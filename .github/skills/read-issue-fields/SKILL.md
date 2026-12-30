---
name: read-issue-fields
description: Read GitHub issue fields (Priority, Effort) and issue Type with gh api graphql. Use when triaging or filtering open dotnet/winforms issues labeled NewApi-Net11 by Priority or Effort, or when looking up issue fields for one or more issue numbers.
---

# Read GitHub issue fields

## Workflow

1. **Identify the issue numbers.** If the request supplies issue numbers, use those numbers directly and skip the listing. If the request gives filters but no issue numbers, list candidates using the requested state and label. For example, to find open WinForms issues labeled `NewApi-Net11`, run:

   ```powershell
   gh issue list --repo dotnet/winforms --state open --label NewApi-Net11 --json number
   ```

   `gh issue list` defaults to 30 results. For an exhaustive list, set `--limit` high enough to cover all candidates; if the output reaches the limit, increase it or use a paginated listing.
2. **Adapt and run the query.** Replace the example `issue(number: ...)` values with the supplied or discovered issue numbers. Use the single-issue query for one number. For several numbers, use the batch query with one unique alias per issue, reusing the `IssueDetails` fragment. Split long lists into manageable batches. The example numbers are not defaults: `gh` sends the query as written.
3. **Filter locally.** For each issue, read Type from `issueType.name`. Match `Priority` and `Effort` by `field.name` in `issueFieldValues.nodes`, then compare each matching node's `value` with the requested value. Do not assume any order in `nodes` or infer values from the issue's labels.

This is a read-only workflow. `gh issue list` uses state and label to find candidate issues; it does not read or filter by Priority or Effort. Projects v2 fields belong to project items and are queried through `projectItems`; use that path only if the request is about fields on a specific project, not the issue's own fields.

## Run the examples manually

Copilot can construct and run the query dynamically; the workflow does not require a query file in the repository. To reproduce an example manually, use an authenticated `gh` session with read access to the repository. Save **one complete, self-contained GraphQL block at a time** (including the fragment for the batch example) to a temporary file named `issue-fields.graphql`. Replace its contents when switching examples. From the same directory, run:

```powershell
gh api graphql -F 'query=@issue-fields.graphql'
```

Do not commit the temporary query file.

### Single issue: #14795

```graphql
query ReadIssueFields {
  repository(owner: "dotnet", name: "winforms") {
    issue(number: 14795) {
      number
      issueType {
        name
      }
      issueFieldValues(first: 20) {
        pageInfo {
          hasNextPage
          endCursor
        }
        nodes {
          __typename
          ... on IssueFieldSingleSelectValue {
            value
            field {
              ... on IssueFieldSingleSelect {
                name
              }
            }
          }
        }
      }
    }
  }
}
```

### Batch: #14795 and #14838

Aliases give each result a unique key under `data.repository`. The shared `IssueDetails` fragment keeps the selection identical across aliases.

```graphql
query ReadIssueFieldsBatch {
  repository(owner: "dotnet", name: "winforms") {
    issue14795: issue(number: 14795) {
      ...IssueDetails
    }
    issue14838: issue(number: 14838) {
      ...IssueDetails
    }
  }
}

fragment IssueDetails on Issue {
  number
  issueType {
    name
  }
  issueFieldValues(first: 20) {
    pageInfo {
      hasNextPage
      endCursor
    }
    nodes {
      __typename
      ... on IssueFieldSingleSelectValue {
        value
        field {
          ... on IssueFieldSingleSelect {
            name
          }
        }
      }
    }
  }
}
```

## Why there are two inline fragments

- A node in `issueFieldValues.nodes` is an `IssueFieldValue` union member. Its concrete type can be `IssueFieldSingleSelectValue`, `IssueFieldTextValue`, `IssueFieldNumberValue`, `IssueFieldDateValue`, or `IssueFieldMultiSelectValue`, depending on the field. `__typename` identifies the concrete type. The outer fragment selects `value` and `field` only on single-select nodes, the shape used here for Priority and Effort.
- The returned `field` is itself an `IssueFields` union member: `IssueFieldSingleSelect`, `IssueFieldText`, `IssueFieldNumber`, `IssueFieldDate`, or `IssueFieldMultiSelect`. The inner fragment selects `name` on `IssueFieldSingleSelect`. These examples do not read values from the other field types; add matching fragments if you need them.
- The issue's **Type** (for example, `Bug`) is `issueType.name`, not a node's `__typename` (for example, `IssueFieldSingleSelectValue`).

## Verify the result

- Compare the returned `number` with each requested issue number. For a batch, also check that each result under `data.repository` maps to the issue number assigned to its alias in the query.
- Check for GraphQL `errors` even if `data` is present. An error or a null issue result is not evidence that Priority or Effort is absent. Report which issue or selection could not be read.
- Check `issueFieldValues.pageInfo.hasNextPage` for each issue. If it is `true`, read the next page for that issue with `issueFieldValues(first: 20, after: "<endCursor>")`, substituting its returned cursor. Repeat as needed before calling a field missing. If a successful, complete read has no matching node, report the value as **not returned**; do not substitute a default.
- Previously observed results for a sanity check: **#14795** — Type `Bug`, Priority `High`, Effort not returned; **#14838** — Type `Bug`, Priority `High`, Effort `Medium`. These values can change.

Background: [dotnet/winforms#14802](https://github.com/dotnet/winforms/issues/14802).
