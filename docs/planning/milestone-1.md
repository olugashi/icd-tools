# Milestone 1: Core

Requirements ICD-001 to ICD-004 are accepted. A task is **Merged** when a person approved and merged it and CI passed on `main`. The tasks were merged without a recorded result of the `reviewer` agent.

| Task | Requirement | Agent | Depends on | Done when | Status |
| --- | --- | --- | --- | --- | --- |
| T-001 Create the solution and test projects | ICD-001 | `host-developer` | None | Build and an empty test run pass offline | Merged |
| T-002 Load `icd.json` | ICD-001 | `core-developer` | T-001 | Valid and invalid files are tested | Merged |
| T-003 Run `buf` and return a descriptor set | ICD-003 | `host-developer` | T-001 | The example compiles, and syntax errors include a line | Merged |
| T-004 Convert the descriptor set to the model | ICD-003 | `core-developer` | T-002, T-003 | Every listed construct is tested | Merged |
| T-005 Write modules | ICD-004 | `core-developer` | T-004 | Saving twice gives identical bytes | Merged |
| T-006 Save safely | ICD-004 | `host-developer` | T-003, T-005 | A failed check leaves all files unchanged | Merged |
| T-007 Check the Git state | ICD-002 | `host-developer` | T-001 | Every documented state is tested | Withdrawn, see [decision 0011](../decisions/0011-the-tool-does-not-use-git.md) |
| T-008 Round-trip and failure tests | ICD-001 to ICD-004 | `qa-engineer` | T-002 to T-007 | Every acceptance criterion has a result | Merged |
