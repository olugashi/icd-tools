# 0011: The tool does not use Git

**Status:** Accepted

**Context:** The tool refused to open a project or to export into a folder outside a Git repository, and asked for a confirmation when files were not committed. Users had to create repositories only to satisfy the tool.

**Decision:** The tool works with any folder. It does not read the Git state, does not create repositories, and does not include Git. The user decides how projects and exported files are kept.

**Consequences:** Users start without knowing Git, and the setup file is smaller. The tool no longer warns before a user edits an old copy, so users of a shared repository must pull first. A file with a merge conflict still does not open, because it cannot be compiled.
