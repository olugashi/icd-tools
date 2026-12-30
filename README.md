# icd-tools

A local, offline editor for Interface Control Documents (ICDs) that are stored as Protocol Buffers.

System engineers define messages in tables. The tool writes clean `.proto` files, one per module, and blocks changes that would break existing consumers.

> **Status: early development.** The current version is for trial use, and the file format can still change.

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
| Create HTML, Word and PDF documents of each published version | First release |
| Commit, branch, merge or push | No, use Git |
| Export projects that build a NuGet package (C#) or a wheel (Python) | First release |
| Generate code for other languages | Later. Until then, use `protoc` or `buf` |

## How it works

A project is a folder with an `icd.json` file and a `proto/` directory. The `.proto` files are the source of truth. There is no database and no network access.

See [`examples/ground-station`](examples/ground-station) for a complete project.

## Download

[Download the setup file for Windows](https://github.com/olugashi/icd-tools/releases/latest/download/IcdTools-Setup.exe). It contains everything, and needs no administrator rights and no network. All versions are on the [releases page](https://github.com/olugashi/icd-tools/releases).

The file is not signed, so Windows can show a warning.

## Build and run

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22](https://nodejs.org/) and Git. Then run:

```sh
node build/get-tools.mjs
cd src/icd-ui
npm ci
npm run build
cd ../..
dotnet run --project src/Icd.Host
```

The browser opens. Choose a folder that contains a project. The project must be in a Git repository, so copy `examples/ground-station` to a repository of your own to try it.

### Test

```sh
dotnet test icd-tools.slnx
npm test --prefix src/icd-ui
```

### Package

The version is in `Directory.Build.props`. To publish it, describe it in `CHANGELOG.md`, and start the **Release** workflow on the Actions page. It runs all checks, and creates the Git tag and the release with the setup file.

```sh
node build/package.mjs win-x64
```

This creates `artifacts/IcdTools` with the program, `buf` and Git. CI turns it into one setup file, `IcdTools-Setup-<version>.exe`, with [Inno Setup](https://jrsoftware.org/isinfo.php), and tests it.

Users copy the setup file to a Windows computer and start it. They need no .NET, no Git, no administrator rights and no network. The file is not signed, so Windows can show a warning.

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

[Apache License 2.0](LICENSE). Releases contain [third-party software](THIRD_PARTY_NOTICES.md).
