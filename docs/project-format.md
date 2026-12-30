# Project format

Each project is an independent folder:

```text
ground-station/
  icd.json              project file
  baseline.binpb        last published version, created on first publish
  documents/            documents of the published versions, created by the tool
  proto/
    icd/v1/options.proto
    common/v1/common.proto
    navigation/v1/navigation.proto
```

## icd.json

The project file lists the modules, much like a `.sln` file lists projects. Its schema is [`schemas/icd.schema.json`](../schemas/icd.schema.json).

| Property | Required | Meaning |
| --- | --- | --- |
| `formatVersion` | Yes | Version of this file format. Currently `1` |
| `name` | Yes | Display name of the project |
| `version` | Yes | Semantic version of the ICD |
| `modules[].name` | Yes | Unique module name |
| `modules[].path` | Yes | Path to the `.proto` file, relative to `icd.json` |
| `modules[].owner` | No | Person or team responsible for the module |

Messages and fields are never stored here. They exist only in the `.proto` files.

A `.proto` file that is missing from the list is reported, and the tool offers to add it. A listed file that does not exist is an error. `options.proto` belongs to the tool and is not listed.

## Modules

- One module is one `.proto` file with its own package, such as `navigation.v1`.
- Types used by more than one module belong in a shared module, such as `common`.
- Modules must not import each other in a cycle.
- Projects do not share modules in format version 1.

## ICD metadata

Units, ranges and transport details are stored as custom options, so they stay next to the message they describe:

```proto
message PositionReport {
  option (icd.v1.message) = {
    source: "navigation"
    target: "display"
    rate_hz: 10
    transport: { exchange: "icd.navigation" routing_key: "position.report" }
  };

  // Speed over ground.
  double speed = 2 [(icd.v1.field) = { unit: "m/s" min: 0 max: 350 }];
}
```

The option `icd.v1.message` also marks a message that is sent on its own. A message without it is a **structure**, such as a common header, that is only a part of other messages. Programs that watch, inject or record traffic use this mark to find the messages.

Protocol Buffers does not enforce these values at run time.

## Formatting

The tool owns the formatting of module files. It loads manual edits, but the next save of that module rewrites its layout. Comments attached to messages, fields and enums are kept.
