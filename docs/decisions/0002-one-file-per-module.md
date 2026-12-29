# 0002: One .proto file per module

**Status:** Accepted

**Context:** Protocol Buffers best practices recommend one top-level definition per file. System engineers review and approve an interface as a whole.

**Decision:** Each module is one file with one package.

**Consequences:** A module is easy to review and assign to an owner. Files are larger and depend on each other more than with one definition per file.
