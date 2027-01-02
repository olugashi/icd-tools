# Requirements

All requirements are **Accepted**. IDs are never reused.

## Milestone 1: Core

### ICD-001: Open a project

The tool loads a project from its `icd.json` file.

- A valid project loads with all its modules.
- An invalid `icd.json` gives an error with the property name.
- A listed module that does not exist gives an error with its path.
- An unlisted `.proto` file is reported and does not stop loading.

### ICD-002: Check Git before opening

Withdrawn. Version control is the task of the user. See [decision 0011](decisions/0011-the-tool-does-not-use-git.md).

### ICD-003: Read modules

The tool converts proto3 modules into the ICD model.

- Messages, nested messages, enums, `repeated`, `map`, `oneof`, `optional` and `reserved` are read.
- Comments and ICD metadata are read.
- A syntax error gives the file and line.
- An unsupported construct gives an error. It is never dropped silently.

### ICD-004: Write modules

The tool writes each module to its `.proto` file.

- Loading, saving and loading again gives an identical model.
- Saving twice without a change gives identical bytes.
- A module that did not change is not rewritten.
- If a check fails, all original files stay unchanged.

## Milestone 2: Editor

### ICD-010: Choose a project

The user opens the folder of a project. One project is open at a time.

- Any folder with an `icd.json` file can be opened. The tool does not check for a Git repository.
- A new project is created in a folder that the user chooses. A folder that already contains a project is refused.
- The start screen lists the projects of one folder that the user chooses. Without a choice, it lists the first project that was opened.
- A project can be removed from the list and put back. Its files are not deleted. Opening it also puts it back.

### ICD-011: Edit a message

The user adds, changes, reorders and deletes fields in a table, without writing `.proto` syntax.

- Name, type, repetition, unit, range and description can be edited.
- The user chooses a standard type, or searches the types of any module, such as `common`. The tool never guesses between two types with the same name.
- A type from another module is shown with its full name, such as `common.v1.Dough`.
- Rows can be pasted from a spreadsheet.
- An error appears next to the field that caused it.

### ICD-012: Preview

The user sees the resulting `.proto` text of the open module. It is read only.

### ICD-013: Find usages

The user sees every message that uses a type before changing or deleting it.

### ICD-014: Light and dark colours

The user chooses light colours, dark colours, or the setting of the operating system. The browser remembers the choice.

### ICD-015: Separate messages from structures

The user states whether an item is a message, which is sent on its own, or a structure, which is only a part of other messages.

- The tree and the type list show the kind.
- An ICD does not describe the system that uses it: no sender, receiver, rate, broker or address. Such details in a file of an earlier version are reported, and the next save removes them.
- The kind is stored in the `.proto` file, so that other tools can use it.

### ICD-016: Names

The project uses the [names in the compatibility rules](compatibility.md#names). The tool helps to follow them.

- The name of a new enum value starts with the name of its enum, such as `UNIT_TYPE_`. The user types only the rest.
- A name that has only this start counts as missing.
- When an enum that is not published gets a new name, the names of its values follow.
- If no value of an enum has this start, the tool does not add it.

### ICD-017: Move types between modules

The user moves a message, a structure or an enum to another module, to correct a mistake or to reorganize the project.

- A type is dragged in the tree and dropped on a module, or the module is chosen from a list.
- Every field that uses the type, or a type inside it, is updated.
- A move to a module that already uses the name is refused, with the reason.
- If the type was published, the tool says that the move is a breaking change.
- The move can be undone.

### ICD-018: Load existing files

The user chooses one or more `.proto` files from any folder. Each file becomes a module of the project. The original files do not change.

- The folder in the project follows the package of the file, and `import` lines are changed to match.
- If a file imports another file that is neither chosen nor in the project, the tool names the missing file.
- A file without a package, with a used name, with an error or with unsupported syntax is refused with the reason. Then no file of the project changes.
- Changes must be saved first.

### ICD-019: Find the way in a large project

The user works with hundreds of messages, structures and enums.

- Modules can be collapsed and expanded. The choice is kept for the next time.
- The list can show only messages, structures or enums, together with the search.
- The list and the side panel can be made wider or narrower. The width is kept for the next time.
- The user sees what is inside the type of a field, including types inside it, without leaving the message.
- After opening a type from a message, the user can return to the same field.

## Milestone 3: Compare

### ICD-020: Protect published numbers

The tool enforces the [compatibility rules](compatibility.md).

- Reordering fields never changes a number.
- Deleting a published field reserves its number and name.
- A reserved number or name cannot be used again.

### ICD-021: Compare

The user compares the project with its published version or with another project folder. Breaking changes are marked.

### ICD-022: Publish

The user publishes a version. The tool suggests its number and updates `icd.json` and `baseline.binpb`.

- Publishing is one step: it saves the changes, publishes the version and creates its documents.
- Publishing is blocked while the project has errors.
- A breaking change requires a new major version.

## Milestone 4: Package

### ICD-031: Export code projects

The user exports the published version as source projects for programs. Each project builds one package with all modules.

- C# (NuGet) and Python (wheel) are supported. Another language needs one new class.
- The projects are saved in any folder that the user chooses, except the `proto` folder of the project. The user can create a new folder for them. Files that proto-icd did not create are never changed.
- The namespace in C# is the project, the module and the version, such as `TownBakery.Common.V1`. A namespace that the module already has is kept.
- The NuGet package has the name of the project, and every build of the C# project creates it.
- The package has the version of the ICD. The same version always gives the same files.
- Units and ranges appear as comments in the code. A message that is sent has the comment line `Kind: message`, so that other tools can tell it from a structure.

### ICD-032: Example programs for RabbitMQ

An example shows how C# programs send and receive the messages of an ICD with RabbitMQ.

- Sending, receiving and decoding are in a separate NuGet package that works with every exported ICD.
- The connection, exchanges, queues and addresses come from a JSON configuration file, not from the ICD and not from the code.
- A message that cannot be decoded is reported and rejected, and the next messages are still received.
- The example is not part of the installed program, which stays offline.

### ICD-030: Install offline

The user starts one setup file on a Windows computer. It contains everything that the program needs.

- It needs no administrator rights, .NET installation or network.
- It opens the browser and accepts connections only from the same computer.
- An update keeps the settings, and removing the program keeps the projects.

### ICD-033: Linux version

The user unpacks one file on a Linux computer (x64) and starts the program. Everything in ICD-030 about administrator rights, the network and other computers is also true here.

- It needs no .NET and no other package of the system. PDF files need a browser, as on Windows.
- CI starts it in an empty container without a network, and publishes a version of the example with it.

### ICD-034: Docker image for Linux

The user starts the program as one Linux image, without a network.

- The image contains `buf` and a browser, so that all documents are created, also with Hebrew and Arabic texts.
- The projects are in a folder of the computer, and their files belong to the user, not to root.
- Only the same computer can open the program. See [decision 0013](decisions/0013-the-container-listens-on-all-addresses.md).
- The image can be moved to a closed network as a file.

## Milestone 5: Document

### ICD-040: Create documents of a version

After the user publishes a version, the tool creates the documents that describe it.

- Each module with messages gets one document, and one more document contains all modules.
- Each document is an HTML, a Word and a PDF file. The name contains the version, such as `ICD-1.2.0-oven.pdf`.
- The files are in the folder `documents` of the project. Documents of earlier versions stay.
- A message is shown with all fields of its structures and all values of its enums.
- If a file could not be created, the user can try again. This is not offered while the project has changes.
- A version stays published if its documents cannot be created. The user sees the reason.
- The files need no network. PDF files need Microsoft Edge or Google Chrome. Without one, the other files are created.

### ICD-041: Beginner's guide

A new user can create an ICD with a guide in English, without knowledge of Protocol Buffers.

- The guide is one PDF file with pictures of the program, a linked table of contents and links to more information.
- It builds one example project from an empty folder to a published version.
- It explains every property of a module, message, field and enum, with the values that can be entered.
- It explains **One**, **Optional**, **List** and **Map**, each with an example.
- The example data is invented.

### ICD-042: Project site

A visitor understands in one page what proto-icd does, and can download it.

- The page is in `site/`. A change on `main` publishes it to GitHub Pages.
- It shows pictures of the program with the example project, in light and dark colours.
- It links to the download, the beginner's guide and the source code.
- It lists all tools of the family, proto-icd, Proto Monitor and proto-recorder, each with its version. A release of a tool updates its version here.
- It fits the screen of a phone, and loads nothing from other servers.
