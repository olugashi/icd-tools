# 0003: Git stays outside the tool

**Status:** Accepted

**Context:** The tool could commit, branch and merge for the user.

**Decision:** The tool only reads the local Git state. Users commit, pull and push with their own Git client.

The Windows package includes a copy of Git, so that the check works on every computer. The program still only reads with it.

**Consequences:** The tool cannot damage a repository and needs no credentials. It cannot detect remote changes that were not fetched.
