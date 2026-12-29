# 0005: buf is the only external compiler

**Status:** Proposed

**Context:** The first design used `protoc` to compile modules and `buf` to find breaking changes. `buf` also compiles, reports errors with line numbers as JSON, and keeps comments in its output.

**Decision:** Ship and run `buf` only. Read its descriptor set with a small reader in `Icd.Core`, without the `Google.Protobuf` package.

**Consequences:** There is one tool less to ship, and the core library has no dependencies. The reader must know the field numbers of `descriptor.proto`, which are stable.
