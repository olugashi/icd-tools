# Dialog: Export code

**Requirement:** ICD-031

**Purpose:** give programmers the types of a published version.

The dialog shows the published version, one checkbox with the package name for each language, and the folder. It remembers the folder of the last export for each project.

| State | What the user sees |
| --- | --- |
| Not published | An explanation, and no export |
| Changes after the published version | A note that they are not included |
| Folder is inside the `proto` folder of the project, or has other content | The reason, next to a way to choose another folder |
| Exported | The folder, and what to do next |
