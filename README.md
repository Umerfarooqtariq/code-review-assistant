# Code Review Assistant

A small reviewer that reads a code snippet and reports **three things to fix and one thing the code does well**, before it reaches a human reviewer.

Built with C# on ASP.NET Core (Razor Pages, .NET 9). No API key, no internet, no external service — the reviewer is twelve rules written in C#, so every verdict can be traced to the rule that produced it.

![The reviewer working on a messy C# method](docs/screenshots/1-order-processing.png)

## Why rules instead of an API call

A reviewer that developers will actually trust has to be able to answer *why*. Each finding here names the rule that fired and the line it fired on, so a developer can disagree with the rule rather than argue with a black box. It also means the same snippet always gets the same review, which matters if this ever runs in a build.

## The twelve rules

| Rule | What it looks for | Severity |
| --- | --- | --- |
| `long-method` | A function body over 30 lines | High |
| `deep-nesting` | Code more than 3 levels deep inside its own method | High |
| `swallowed-error` | An empty `catch` block, so failures pass silently | High |
| `long-parameter-list` | More than 4 parameters | Medium |
| `magic-number` | A bare number with nothing to say what it means | Medium |
| `weak-name` | Names like `temp`, `data`, `flag`, or a stray single letter | Medium |
| `debug-leftover` | `Console.WriteLine`, `console.log`, `print(` left in the logic | Medium |
| `repeated-line` | The same statement written three or more times | Medium |
| `long-line` | A line over 120 characters | Low |
| `commented-out-code` | Code commented out instead of deleted | Low |
| `unfinished-work` | `TODO`, `FIXME`, `HACK`, `XXX` markers | Low |
| `mixed-naming` | `snake_case` and `camelCase` in the same file | Low |

Everything the rules find is scored — high costs 12 points, medium 7, low 3, starting from 100. The three shown are the worst ones, capped at one per rule so the developer gets three *different* problems rather than three versions of the same complaint.

## The positive note

The reviewer looks for something the code genuinely does well and reports the first thing it finds: guard clauses at the top of a function, named constants instead of bare numbers, functions kept under twenty lines, comments that explain *why*, consistent naming, or method names that say what they do.

If a snippet is clean, it says so rather than inventing a complaint to fill the slot:

![A clean Python snippet scoring 100](docs/screenshots/3-invite-expiry.png)

## Running it

```bash
dotnet run --project CodeReviewAssistant.csproj
```

Then open <http://localhost:5045>. Three sample snippets are built in — a messy C# method, a JavaScript function with vague names, and a small clean Python function — so there is something to try immediately.

## Where the code lives

| File | What it does |
| --- | --- |
| `Review/CodeReviewer.cs` | The twelve rules, the scoring, and the positive note |
| `Review/Finding.cs` | One thing the reviewer noticed |
| `Review/ReviewResult.cs` | The score, the top three, and the positive note |
| `Review/ParsedMethod.cs` | A function spotted in the snippet |
| `Review/Samples.cs` | The three demo snippets |
| `Pages/Index.cshtml` | The page |

## Languages

Method detection handles C#, Java, JavaScript and Python shapes. The line-level rules are mostly language-agnostic and work on anything C-like.

## Data

No dataset. The three sample snippets were written for this demo and are not taken from any real codebase.
