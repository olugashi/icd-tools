# Architecture

icd-tools is one local process. It serves a web UI and works on files in a project folder.

```mermaid
flowchart TD
    UI[Web UI<br>React, TypeScript] -->|REST on 127.0.0.1| API[Host<br>ASP.NET Core]
    API --> Core[Core library]
    Core --> Reader[Proto reader]
    Core --> Writer[Proto writer]
    Core --> Checks[Validation]
    Reader --> Protoc[protoc]
    Checks --> Buf[buf breaking]
    Writer --> Files[(Project folder)]
    Protoc --> Files
    Buf --> Files
    API -->|read only| Git[Local Git]
```

## Components

| Component | Responsibility | Must not |
| --- | --- | --- |
| Core library | ICD model, numbering, validation, versioning | Depend on the UI, the host or a message broker |
| Proto reader | Convert a `FileDescriptorSet` from `protoc` into the ICD model | Parse `.proto` text itself |
| Proto writer | Write deterministic `.proto` text | Change a file whose model did not change |
| Host | Serve the UI and API, start external tools | Listen on any address other than loopback |
| Web UI | Edit and display the model | Access files directly |

## Saving a project

1. Write the changed modules to a temporary folder.
2. Compile all modules together with `protoc`.
3. Compare them with `baseline.binpb` using `buf breaking`.
4. If a file on disk changed since it was loaded, stop and show the difference.
5. If every check passes, replace the files. Otherwise, show each error next to the field that caused it.

## Opening a project

The tool runs `git status` on the project folder. It never writes to the repository.

| Local Git state | Behaviour |
| --- | --- |
| Clean | Open |
| Uncommitted changes | Show the changes, open after confirmation |
| Unresolved merge conflict | Refuse to open |
| Behind the upstream branch | Warn, suggest `git pull`, open after confirmation |
| Not a Git repository | Refuse to open and explain why |

The check is local. It knows the upstream branch only as of the last `git fetch`, so the UI shows when that was.

## Offline use

The tool makes no network requests. `protoc`, `buf`, fonts and icons ship with it. Git must already be installed.
