# 0006: Changing a transport address is breaking

**Status:** Proposed

**Context:** The exchange and routing key are ICD metadata. Protocol Buffers and `buf` do not see a change in them, but a receiver that listens to the old address gets no messages.

**Decision:** Changing or removing a published exchange or routing key is a breaking change. Setting one for the first time is not.

**Consequences:** Such a change needs a new major version.
