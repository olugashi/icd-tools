# icd-tools

A local, offline editor for Interface Control Documents (ICDs) that are stored as Protocol Buffers.

System engineers define messages in tables. The tool writes clean `.proto` files, one per module, and blocks changes that would break existing consumers.

> **Status: early development.** Project loading and the Git check exist. There is no editor or release yet, and the file format can still change.

## Why

- Writing `.proto` by hand requires syntax knowledge that many system engineers do not have or need.
- An ICD needs more than types: units, ranges, rates, owners and transport addresses.
- Reordering or deleting a field must never silently change the wire format.

## What it does

| Capability | Included |
| --- | --- |
| Edit modules, messages, fields and enums in a table | First release |
| Read and write `.proto` files (proto3) | First release |
| Lock published field numbers and reserve deleted ones | First release |
| Compare with the last published version | First release |
| Check the local Git state before opening a project | First release |
| Generate a readable ICD document | Later |
| Commit, branch, merge or push | No, use Git |
| Generate C#, C++ or other code | No, use `protoc` or `buf` |

## How it works

A project is a folder with an `icd.json` file and a `proto/` directory. The `.proto` files are the source of truth. There is no database and no network access.

See [`examples/ground-station`](examples/ground-station) for a complete project.

## Build and test

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Git, then run:

```sh
dotnet test icd-tools.slnx
```

The first build downloads the test packages from NuGet.

## Documentation

- [Architecture](docs/architecture.md)
- [Project format](docs/project-format.md)
- [Compatibility rules](docs/compatibility.md)
- [Requirements](docs/requirements.md)
- [UX guidelines](docs/ux/guidelines.md)
- [Roadmap](docs/roadmap.md)
- [Development process](docs/development-process.md)
- [Design decisions](docs/decisions/README.md)

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md). Report security problems as described in [SECURITY.md](SECURITY.md).

## License

[Apache License 2.0](LICENSE)
