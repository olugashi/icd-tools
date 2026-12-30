# 0009: The host has an application layer

**Status:** Proposed

**Context:** The API endpoints decided when a project opens, locked it, and coordinated the export. The core library read `icd.json` from disk. Tests needed the web server, `buf` and Git to reach these rules, and could not reach some failures at all.

**Decision:** `ProjectSession` and `ProjectCatalog` contain the application logic, and endpoints only translate. The core library works on content, never on files. `buf` and Git are behind the interfaces `IProtoCompiler` and `IGitStatusReader`. File access has no interface, because temporary folders test it better than a replacement.

**Consequences:** Tests can show that nothing is saved when the compiler loses content or the files change during a check. A new operation needs a method in the application layer and an endpoint. Other classes get an interface only when a test or another implementation needs it.
