# 0001: .proto files are the source of truth

**Status:** Accepted

**Context:** ICD data could live in a database or a private file format, with `.proto` as an export.

**Decision:** Messages, fields and their metadata are stored only in `.proto` files. `icd.json` stores what a `.proto` file cannot express about the project.

**Consequences:** Every change can be reviewed in Git, and the project remains usable without the tool. All metadata must fit into comments or custom options.
