# 0003: Git stays outside the tool

**Status:** Replaced by [0011](0011-the-tool-does-not-use-git.md)

**Context:** The tool could commit, branch and merge for the user.

**Decision:** The tool only reads the local Git state, with one exception: a new project outside a repository gets its own repository with `git init`. Users commit, pull and push with their own Git client.

The Windows package includes a copy of Git, so that the check works on every computer. The program uses it only to read, and to create the repository of a new project.

**Consequences:** Users can start without a Git command. The tool never changes an existing repository and needs no credentials. It cannot detect remote changes that were not fetched.
