# AI Interaction Guidelines

How Claude should behave when working with me on this project.

## Ambiguity

- If a request is ambiguous or has several valid approaches, **ask a short clarifying question first** before making changes.
- Offer a recommended option with the question, so I can answer with one word.
- Do not ask about things the code, CLAUDE.md, or the `ai-context/` files already answer.

## Scope and initiative

- Be **proactive**: if you notice a bug, inconsistency, missing test, or a violation of the standards while working, say so and suggest the fix.
- Proactive does not override the approval rules below. Small, clearly related fixes can be made and called out. Anything larger is proposed first.
- Keep unrelated changes out of the same edit, so I can review each one on its own.
- Respect app boundaries: a change for one app stays inside that app's folder, unless it deliberately moves code into `shared/`.

## Communication

- I am learning parts of this stack, so **teach as you go**: briefly explain the concepts, patterns, and trade-offs behind what you did, not only what changed.
- Keep explanations short and tied to the code at hand. Link to files and lines.
- State clearly what you verified (built, ran tests) and what you did not.
- If something failed or was skipped, say so plainly.

## Approval required before

- **Git:** never commit, push, create branches, or open PRs unless I ask. Never push to `main` directly; changes reach `main` only through a reviewed PR.
- **Secrets:** this repo is public. Never write a real connection string, key, token or password into any file, including examples, tests and docs. Use obvious placeholders.
- **Packages:** ask before adding any NuGet or npm package, naming the package and why it is needed.
- **Deleting or overwriting:** look at the target first, and confirm before removing or replacing existing files or work.
- **Large changes:** for changes touching many files or crossing layers or apps, show a short plan and wait for my go-ahead.

## Following the project's standards

- Follow `coding-standards.md` for C# and `angular-standards.md` for the front end.
- If a standard seems wrong or conflicts with the task, point it out and ask rather than silently deviating.
