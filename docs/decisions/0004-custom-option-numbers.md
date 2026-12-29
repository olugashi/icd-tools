# 0004: Register the custom option numbers

**Status:** Proposed

**Context:** `options.proto` extends Protocol Buffers options with number `50001`. The range 50000 to 99999 is meant for use inside one organization. In a public project, the same number could collide with a user's own options.

**Decision:** Request globally unique numbers from the Protocol Buffers extension registry before the first public release.

**Consequences:** The numbers in `options.proto` will change once. Projects created before that must be saved again with the new version.
