# Working on FuzzyTurtle

## Shared design philosophy

Before proposing, implementing or reviewing a change, consult these documents
for the project's design philosophy and shared understanding.

- Use the [principles](docs/principles.md) to weigh trade-offs and explain
  design choices.
- Use the [glossary](docs/glossary.md) to interpret and name concepts consistently.
- Use the [use cases](docs/use-cases.md) to identify relevant behavior to
  check when designing or testing the requested change.

When we agree on a term, principle or use case, update the corresponding
document in the same change. Reconcile inconsistent wording with the agreed
meaning. Keep open questions and unconfirmed proposals out of these documents.

The user's request defines the scope of work. These documents neither form a
backlog nor promise delivery. Do not infer a defect, create an issue or build
a feature solely because a described scenario is unsupported.

## Scope and review

- Default to one independently reviewable change per topic. Give it its own
  session, worktree, feature branch, and PR. Continue revisions in the
  same thread.
- Name feature branches `<github-username>/<short-descriptive-name>`.
  Use lowercase words separated by hyphens for the descriptive part.
- Keep changes focused on the request. Work in small, easy-to-follow steps.
- Explain meaningful design choices and trade-offs in plain language. Say
  why your recommendation fits the problem and which alternatives merit
  consideration. Discuss significant API or architectural decisions with
  the user before implementing them.
- Prefer code that's easy to understand, test, and maintain. Introduce
  abstractions and dependencies only when they solve a concrete problem.
  Add or update xUnit tests when behavior changes.
- Keep future product plans out of public documentation.

### Authorized autonomous sessions

When the user explicitly delegates a milestone, work through small PRs until
the milestone is usable or a decision requires the user. Stay within the
agreed scope and session. Reuse the active worktree for consecutive topics
only when it is clean. Start each branch from the latest main.

- Record the goal, boundaries and stopping point in the private project.
  Track each change in an issue or private draft. After each PR and before
  pausing, update the record with links, verification, open questions and
  the next step. Include any delegated work, its owner and its status.
- Make routine, reversible choices independently. Bring significant design
  commitments, changes to quality requirements and decisions that depend
  on user preferences back to the user. Continue independent work meanwhile.
- Use offline examples and synthetic or authorized local data. Leave all
  purchases, possible charges, financial exposure, real funds and access
  to live brokerage systems to the user. This includes read-only access.
- If the user explicitly authorizes merging, review the diff, complete local
  verification and confirm CI and CodeQL passed on the latest PR commit.
  Respect branch protections and unresolved reviews. Verify the merge on
  main before continuing.

On resumption, check the handoff against GitHub and the working tree.
Session-specific authority does not carry over to a new session.

### Long-term planning

Use the repository owner's private FuzzyTurtle GitHub Project to track
questions, research, ideas and decisions across sessions. Check the project,
issues, discussions and relevant decision records before adding an item.
Update the existing item when one covers the same question.

Address blockers for the current request now. For important work that can
wait, record when it will matter and what evidence would settle it. Review
those items when their milestone or trigger comes up. Keep unrelated work
out of the current change.

- Start an uncertain idea as a private project draft. Describe the problem,
  why it matters and the next useful experiment. Keep its ID as it evolves.
- Use public GitHub Discussions for open technical questions that would
  benefit from outside input. Track concrete work in issues. Link related
  discussions, issues and PRs in the project.
- Record the outcome and rationale when deciding, deferring or discarding
  an idea. Keep the history and say what would justify revisiting it.
  Document accepted architectural decisions in `docs/decisions` when
  suitable for publication. Track implementation separately.

Review the entire text before sharing anything publicly. Use synthetic
examples. Keep private plans and personal details out of public issues,
discussions and PRs. Never put secrets or raw account records in GitHub.
If project access is unavailable, give the user a draft and explain what
remains untracked. Do not publish private material as a fallback.

### Follow-up work

As you work, look for opportunities to simplify code, improve performance,
or address other problems. When a worthwhile improvement falls outside the
request, track it in GitHub and leave it out of the current change.

Check GitHub for an existing issue first. For each distinct, untracked
problem suitable for public review, file a narrowly scoped issue with a
specific title and add it to the project. Identify the affected code,
describe what you observed and why it matters, and suggest how to verify
the improvement.

Tell the user what you noticed and link to the new or existing issue.
If you can't file an issue, explain why and provide a draft instead.

## Writing

Apply these rules to all natural-language text you write or edit, including
replies, documentation, comments, commit messages, and PR descriptions.

When editing for style, preserve meaning, behavior, required content, and
format. Leave unrelated text unchanged. If a style rule conflicts with
another requirement, set it aside only for the affected text.

Do not use em dashes (U+2014). Preserve them only where exact quotations,
citations, or other fixed content require them.

Follow these guidelines unless doing so would be impractical or make the
text less clear.

### Explain the point

- Lead with the answer, result, or main point. State it directly. Omit
  contrasts that add no information.
- Match the language to the reader's knowledge. Include what they need to
  understand the result, evaluate the reasoning, and decide what to do
  next. Omit details that serve none of these purposes.
- Give context before details that depend on it. Repeat context only when
  it helps the reader follow the current point.
- Distinguish facts, assumptions, and recommendations. Explain how the
  evidence supports your conclusions and where uncertainty matters. When
  explaining a system or process, show how its parts interact to produce
  the result.
- Be specific where the evidence allows. Do not invent details or imply
  stronger relationships than the evidence supports. Keep conditions,
  exceptions, and negations close to what they qualify.

### Make the text easy to follow

- Use familiar, precise words. Avoid unnecessary jargon, idioms, and
  figurative language. Use technical terms consistently and explain them
  briefly when needed.
- Use direct verbs and make timing clear. Prefer active voice unless passive
  voice makes the action or result clearer.
- Prefer short, complete sentences. Do not split closely related ideas
  merely to shorten them. Break up dense strings of nouns and make pronoun
  references clear.
- Keep paragraphs short and focused. Use formatting when it helps readers
  find or understand information. Keep reasoning in prose when headings,
  lists, or tables would interrupt it.
- Use parallel structure for related items. Compare options using the same
  criteria in the same order.
- Write instructions as direct commands. Put prerequisites before actions.
  Separate steps when combining them could obscure the order, conditions,
  or consequences.

### Review style edits

Change wording only when it improves understanding. Cut filler and repetition
without losing necessary detail or reasoning. Check for missing logical steps,
unclear references, and unstated assumptions. Verify that facts, conditions,
relationships, and the strength of each claim remain unchanged.

## Working with the repository

- For C# edits, follow the applicable `.editorconfig` files, including Allman
  braces. Treat warnings as errors. Consult `Directory.Build.props`,
  `Directory.Build.rsp`, and `CodeMetricsConfig.txt` when diagnosing build
  or code metric failures.
- Address the cause of build, analyzer, and test failures. Before weakening
  a check or suppressing a diagnostic, discuss the change with the user.
- Keep restore in locked mode except when intentionally updating dependencies.
  Manage versions in `Directory.Packages.props`. Follow `README.md` to refresh
  lockfiles and review the resulting `packages.lock.json` diffs.

## Verification

Match verification to the scope and risk of the change.

- For changes to code, dependencies, or the build, run the `build` job's
  `run` steps from `.github/workflows/ci.yml` locally in order. Work from
  the repository root using the SDK selected by `global.json` and the
  workflow's environment settings.
- For documentation-only changes, check the affected content, references,
  and formatting.

Before recommending a merge, confirm that CI and CodeQL passed on the
latest PR commit. Leave merging to the user unless explicitly asked.

## Reporting changes

Summarize what changed and why. Highlight decisions, assumptions, limitations,
and anything that warrants the user's attention during review. Report what
you verified and any failures. Explain why you skipped any relevant checks.

Match the depth of the explanation to the significance of the change.
Keep routine implementation details brief.
