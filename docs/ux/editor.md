# Screen: Editor

**Requirements:** ICD-011, ICD-012, ICD-013, ICD-020

**Purpose:** define messages without knowing `.proto` syntax.

## Layout

- **Top bar:** project, branch, published version, unsaved changes, undo, redo, save, close and colours.
- **Start side:** tree of modules, messages and enums, with search. Each module and message can add a child.
- **Centre:** the selected module, message or enum.
- **End side:** tabs for the preview, problems and changes.

## Field table

Columns: number, name, type, repetition, unit, minimum, maximum and description. The number cannot be edited.

| Key | Action |
| --- | --- |
| Tab, Shift+Tab | Next or previous cell |
| Up, Down | Same column in the row above or below |
| Enter | Accept the cell and move down. In the last row, add a field |
| Escape | Restore the cell |
| Alt+Up, Alt+Down | Move the row |
| Ctrl+Delete | Delete the row |
| Ctrl+V | Paste one or more rows from a spreadsheet, starting at the current cell |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+S | Save |

### Choosing a type

The user decides where a type comes from. A click in the type cell, or F4, opens a list with one group for the **standard types** and one group for **each module**, such as `common`. The buttons above the list show one source only.

Typing searches names, modules and packages: `common pos` finds `Position` in `common`. Up and Down move in the list, and Enter chooses. A type from another module adds the import to the file.

A type of the open module is shown by its name. A type of another module also states the module: `common::Position`. The same text can be typed or pasted. This form exists only in the editor; the `.proto` file contains `common.v1.Position`.

Common words such as `text` or `integer` are accepted. A name that exists in two modules is never guessed: the cell shows an error until the user chooses one.

Rare settings are below the table and apply to the selected field: full description, choice group, map key and outdated.

## States

| State | What the user sees |
| --- | --- |
| Empty message | An explanation and **Add field** |
| Problem | The text under the row, a red cell and a count in the **Problems** tab |
| Unsaved | A mark in the top bar. The browser warns before the page closes |
| Deleted published field | The number and name appear in the **Retired** line |
| Files changed on disk | A dialog that lists the differences, with **Load from disk** and **Save mine** |

Deleting a type or module first lists where it is used.
