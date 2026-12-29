# Milestone 1: Core

Requirements ICD-001 to ICD-004 are accepted. A task is **In review** when its code and unit tests exist but the review and a CI run are not complete.

| Task | Requirement | Agent | Depends on | Done when | Status |
| --- | --- | --- | --- | --- | --- |
| T-001 Create the solution and test projects | ICD-001 | `host-developer` | None | Build and an empty test run pass offline | In review |
| T-002 Load `icd.json` | ICD-001 | `core-developer` | T-001 | Valid and invalid files are tested | In review |
| T-003 Run `buf` and return a descriptor set | ICD-003 | `host-developer` | T-001 | The example compiles, and syntax errors include a line | In review |
| T-004 Convert the descriptor set to the model | ICD-003 | `core-developer` | T-002, T-003 | Every listed construct is tested | In review |
| T-005 Write modules | ICD-004 | `core-developer` | T-004 | Saving twice gives identical bytes | In review |
| T-006 Save safely | ICD-004 | `host-developer` | T-003, T-005 | A failed check leaves all files unchanged | In review |
| T-007 Check the Git state | ICD-002 | `host-developer` | T-001 | Every documented state is tested | In review |
| T-008 Round-trip and failure tests | ICD-001 to ICD-004 | `qa-engineer` | T-002 to T-007 | Every acceptance criterion has a result | In review |
