# 0003: Git stays outside the tool

**Status:** Accepted

**Context:** The tool could commit, branch and merge for the user.

**Decision:** The tool only reads the local Git state. Users commit, pull and push with their own Git client.

**Consequences:** The tool cannot damage a repository and needs no credentials. It cannot detect remote changes that were not fetched.
