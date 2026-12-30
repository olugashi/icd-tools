# Compatibility rules

A published field number never changes and is never reused.

A module can be changed freely until its first publish. After that, these rules apply:

| Change | Result |
| --- | --- |
| Add a message, field or enum value | Allowed |
| Change a description, unit or range | Allowed |
| Reorder fields | Allowed. Numbers do not change |
| Delete a field or enum value | Breaking. Its number and name become `reserved` |
| Rename a field | Breaking for generated code and JSON |
| Change a field type | Breaking |
| Move a type to another module | Breaking |
| Change a field number | Not possible in the tool |
| Change a message to a structure | Breaking |
| Change a structure to a message | Allowed |
| Change or remove a published exchange or routing key | Breaking |

## Names

| Item | Example | Rule |
| --- | --- | --- |
| Message, structure, enum | `PositionReport` | Each word starts with a capital letter |
| Field | `ground_speed` | Small letters and underscores |
| Enum value | `UNIT_TYPE_METER` | Capital letters, starting with the name of the enum |
| Enum value 0 | `UNIT_TYPE_UNSPECIFIED` | Ends with `_UNSPECIFIED`, or with `_NONE` if that means the same |
| Module | `fuel_tank` | Small letters, digits and underscores. The package is `fuel_tank.v1` |

The tool requires the rule for modules. For the letters of the other names and for value 0 it shows a recommendation. It does not check that a value starts with the name of its enum.

## Numbering

- Numbers 1 to 15 use a one-byte tag, so the tool suggests them for frequently sent fields.
- Numbers 19000 to 19999 are reserved by Protocol Buffers and are rejected.
- The first value of each enum is `0` and ends with `_UNSPECIFIED`. A name that ends with `NONE`, `NA` or `UNKNOWN` is accepted too.

## Versions

Publishing updates `version` in `icd.json` and replaces `baseline.binpb`. The tool suggests the next version:

| Largest change since the last publish | After 1.3.0 |
| --- | --- |
| Descriptions, units or ranges | 1.3.1 |
| New messages, fields or modules | 1.4.0 |
| Any breaking change | 2.0.0 |

If both versions must run at the same time, create a new package, such as `navigation.v2`, next to `navigation.v1`.

The project folder contains only the latest version. To keep older versions, use version control, such as Git, and tag each published version.
