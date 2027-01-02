# Milestones 2 to 4

A task is **Merged** when a person approved and merged it and CI passed on `main`. The tasks were merged without a recorded result of the `reviewer` agent.

| Task | Requirement | Agent | Status |
| --- | --- | --- | --- |
| T-010 Specify the screens | ICD-010 to ICD-013, ICD-021 | `ux-designer` | Merged |
| T-011 API for drafts, saving and publishing | ICD-010 to ICD-022 | `host-developer` | Merged |
| T-012 Projects screen | ICD-010 | `ui-developer` | Merged |
| T-013 Editor, preview and usages | ICD-011 to ICD-013 | `ui-developer` | Merged |
| T-014 Light and dark colours | ICD-014 | `ui-developer` | Merged |
| T-015 Messages and structures | ICD-015 | `core-developer`, `ui-developer` | Merged |
| T-020 Numbering, validation and comparison rules | ICD-020, ICD-021 | `core-developer` | Merged |
| T-021 Changes panel and publishing | ICD-021, ICD-022 | `ui-developer` | Merged |
| T-030 Windows package | ICD-030 | `host-developer` | Merged |
| T-032 Setup file | ICD-030 | `host-developer` | Merged |
| T-033 Export C# and Python projects | ICD-031 | `core-developer`, `host-developer`, `ui-developer` | Merged |
| T-034 Linux version and Docker image | ICD-033, ICD-034 | `host-developer` | In review |
| T-031 Try the setup file on a clean offline Windows computer | ICD-030 | `qa-engineer` | Ready to run, see below |

ICD-016 to ICD-019 and ICD-040 were delivered in versions 0.3.0 and 0.4.0 without a task in this list.

## How to do T-031

CI installs the setup file on a computer that has a network and developer tools. T-031 needs a person with Windows 10 or 11 Pro, because it uses Windows Sandbox: a new, empty Windows, here without a network.

1. Turn on **Windows Sandbox** in **Turn Windows features on or off**, and restart.
2. Download `ProtoIcd-Setup.exe` from the [latest release](https://github.com/olugashi/proto-icd/releases/latest).
3. In the folder of this repository, run `powershell -ExecutionPolicy Bypass -File build\test-offline.ps1 <path of ProtoIcd-Setup.exe>`.
4. In the window that opens, every line must start with `OK:`, and the last one must be `OK: the project stays`.
5. Then install the setup file from `C:\setup` with a double click. Create a project, publish it, and open the PDF file in its folder `documents`.

The user of the sandbox is an administrator. To check that no administrator rights are needed, also do step 5 on a computer with a standard user. Windows must not ask for a password.

The task is done when the version, the edition of Windows and the result of each step are written here.
