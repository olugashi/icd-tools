# 0007: The message option marks sent messages

**Status:** Accepted

**Context:** Protocol Buffers uses `message` both for something that is sent and for a structure inside it, such as a header. The user, and the tools that watch, inject or record traffic, must tell them apart.

**Decision:** A message with the option `icd.v1.message` is sent on its own, even if the option is empty. A message without it is a structure.

**Consequences:** No new option is needed, and files with sender or address details already have the correct kind. A structure cannot have these details.
