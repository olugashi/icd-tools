# Development process

People decide what is built and what is merged. AI agents do defined work between those two points. Contributors who do not use agents follow the same steps.

```mermaid
flowchart LR
    R[Requirement] --> H1{Human accepts}
    H1 --> X[UX design]
    X --> T[Tasks]
    T --> D[Code and unit tests]
    D --> Q[QA]
    Q -->|defect| D
    Q --> V[Review]
    V -->|finding| D
    V --> H2{Human approves}
    H2 --> M[Merge]
```

Tasks without a screen skip the UX step.

## Responsibilities

| Step | Agent | Result |
| --- | --- | --- |
| Requirement | `product-analyst` | Requirement with acceptance criteria |
| UX design | `ux-designer` | Screen specification |
| Tasks | `project-manager` | Ordered tasks with an owner |
| Code | `core-developer`, `host-developer`, `ui-developer` | Code with unit tests |
| QA | `qa-engineer` | Result for each acceptance criterion |
| Review | `reviewer` | Findings by severity |

The agents are defined in [`.claude/agents`](../.claude/agents), and their shared rules are in [`CLAUDE.md`](../CLAUDE.md).

## Human decisions

A person must approve:

- each requirement and design decision
- any change to the file format or compatibility rules
- each new dependency
- every push, merge and release

## Definition of done

- Every acceptance criterion passed, with evidence.
- All tests pass.
- No blocking or important review finding is open.
- Documentation and `CHANGELOG.md` are updated.

## Repository layout

These folders are created as the milestones need them:

```text
src/Icd.Core/          model and rules
src/Icd.Host/          API and external tools
src/icd-ui/            web UI
tests/Icd.Core.Tests/
tests/Icd.Host.Tests/
tests/Integration/
tests/e2e/
build/                 packaging
```
