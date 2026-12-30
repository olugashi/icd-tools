# Screen: Projects

**Requirements:** ICD-010, ICD-030

**Purpose:** open a project, or create one.

## Layout

A header with the product name. Below it, the buttons **Open project** and **New project**, the projects folder with a **Change folder** button, and a table: project, folder and version. **Remove from list** hides a project without a question, because no file is deleted. A message says so. **Show removed projects** lists them again, with **Put back**.

**Open project** chooses the folder of a project. **New project** asks for a name and a folder, which can be empty or not exist yet.

## States

| State | What the user sees |
| --- | --- |
| No folder chosen | An explanation, **Open project**, **New project** and **Choose projects folder** |
| All projects removed | An explanation and **Show removed projects** |
| No projects found | An explanation and **New project** |
| `buf` is missing | A message at the top that says what to do |
| Project file has an error | The error in the row. The project cannot be opened |
| New project in a folder that has one | The reason, in the dialog |

## Folder dialog

Lists the folders of one level, with **Up**. The path can also be typed or pasted. Where the folder can be new, for an export or a new project, **New folder** asks for a name, creates the folder in the open one and opens it.
