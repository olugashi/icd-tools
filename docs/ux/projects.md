# Screen: Projects

**Requirements:** ICD-010, ICD-030

**Purpose:** choose the folder that contains the projects, then open one project.

## Layout

A header with the product name. Below it, the projects folder with a **Change folder** button, and a table: project, folder, version, branch and Git state. A **New project** button is above the table.

## States

| State | What the user sees |
| --- | --- |
| No folder chosen | An explanation and **Choose folder** |
| No projects found | An explanation and **New project** |
| `buf` or Git is missing | A message at the top that says what to do |
| Project file has an error | The error in the row. The project cannot be opened |
| Uncommitted changes, or behind the server | A dialog that lists the changed files, with **Open anyway** and **Cancel** |
| Merge conflict, or not in Git | A dialog that explains how to solve it. There is no way to continue |

The date of the last fetch is shown next to the Git state, because the check does not contact the server.

## Folder dialog

Lists the folders of one level, with **Up**. The path can also be typed or pasted.
