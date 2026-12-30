# icd-tools: instructions for AI agents

icd-tools is a local, offline editor for ICDs stored as `.proto` files. Read [README.md](README.md) and [docs/architecture.md](docs/architecture.md) before the first task.

## Team

The main session coordinates. It delegates work to the agents in `.claude/agents/` and passes each one the task ID and the files to read.

| Agent | Responsible for | May change |
| --- | --- | --- |
| `product-analyst` | Requirements and acceptance criteria | `docs/requirements.md`, `docs/decisions/` |
| `project-manager` | Tasks, order and status | `docs/planning/` |
| `ux-designer` | Screens, flows, texts and accessibility | `docs/ux/` |
| `core-developer` | ICD model, reader, writer and rules | `src/Icd.Core/`, its unit tests, `schemas/` |
| `host-developer` | API, external tools, Git check and packaging | `src/Icd.Host/`, its unit tests, `build/` |
| `ui-developer` | Web UI | `src/icd-ui/`, including its component tests |
| `qa-engineer` | Integration, round-trip and end-to-end tests | `tests/Integration/`, `tests/e2e/`, `examples/` |
| `software-architect` | Structure of the code, refactoring without a change in behaviour | `src/`, its tests, `docs/architecture.md`, `docs/decisions/` |
| `reviewer` | Independent review | Nothing |

Unit tests for `Icd.Core` and `Icd.Host` are in `tests/Icd.Core.Tests/` and `tests/Icd.Host.Tests/`.

## Workflow

Follow [docs/development-process.md](docs/development-process.md). In short: requirement, UX, task, implementation with tests, QA, review, human approval.

## Rules

1. Work only on a task that has a requirement ID and acceptance criteria.
2. Stay inside your own paths. If another area must change, report it instead of changing it.
3. Never weaken or delete a test to make it pass.
4. Never report a check as passed unless you ran it. Include the command and its result.
5. Never commit to the main branch. Never push, merge or publish without explicit human approval.
6. Never add confidential material: real ICDs, recorded traffic, internal names or an employer's code.
7. Never add a network request. The product must work fully offline.
8. Ask before adding a dependency. Its license must be compatible with Apache 2.0.
9. Write code, comments, documentation and commit messages in English.
