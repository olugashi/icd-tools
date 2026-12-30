# Screen: Editor

**Requirements:** ICD-011, ICD-012, ICD-013, ICD-019, ICD-020

**Purpose:** define messages without knowing `.proto` syntax.

## Layout

- **Top bar:** **← Projects**, which returns to the start screen, project, published version, unsaved changes, undo, redo, save, export and colours.
- **Start side:** tree of modules, messages and enums, with search. Each module and message can add a child.
- **Centre:** the selected module, message or enum.
- **End side:** tabs for the preview, the type of the selected field, problems and changes.
- **Dividers:** drag them to change the width of the outer parts. With the keyboard, Left and Right move them, Home and End go to the limits, and Enter or a double click restores the usual width.

## List of modules

Each module has a button that collapses it. Right and Left on its name do the same. A collapsed module shows how many types it has, and a mark if one of them has a problem. One button collapses or expands all.

**All**, **Messages**, **Structures** and **Enums** choose what the list shows. The search also applies, and looks into collapsed modules. An element around a match stays visible in quiet text. An element that is selected or added elsewhere is always shown, so the search and the choice are cleared if they hide it.

## What is inside a type

The **Type** tab shows the fields or values inside the type of the selected field. The table does not move, so the user keeps the place. It opens with a double click on the type, the **›** button in the cell, or Shift+F4, which also moves the focus. It then follows the selected field.

- A structure inside it opens in place. A type that is already open around it does not open again.
- Up and Down move, Right and Left open and close, and Escape returns to the cell.
- **Open** goes to the type to edit it. **← Back to** returns to the same field of the message. Choosing in the list forgets the way back.
- A standard type, a type that does not exist and an empty type each have an explanation.

## Messages and structures

**Add message** creates something that is sent. **Add structure** creates a part of other messages, such as a header. The tree marks them with **M** and **S**, and the **Kind** list changes one into the other. Only a message shows who sends and receives it, its rate and its address. Inside a message, only structures and enums can be added.

## Loading files

**Load .proto files**, below the tree, opens the file dialog of the browser. Several files can be chosen, which is needed when they import each other. The first new module is selected. While there are unsaved changes, the button is disabled and its tooltip says why.

## Moving a type

A message, structure or enum is dragged in the tree and dropped anywhere on another module, which gets a dashed outline. A type inside a message can be dropped on a module to move it out. The **Module** list above the type does the same with the keyboard. A line above the type tells the result. If the modules now import each other in a circle, the **Problems** tab shows it.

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

### Enum values

The name of a new value starts with the name of the enum, such as `UNIT_TYPE_`, and the cursor is after it.

### Choosing a type

The user decides where a type comes from. A click in the type cell, or F4, opens a list with one group for the **standard types** and one group for **each module**, such as `common`. The buttons above the list show one source only.

Typing searches names, modules and packages: `common pos` finds `Position` in `common`. Up and Down move in the list, and Enter chooses. A type from another module adds the import to the file.

A type of the open module is shown by its name. A type of another module is shown by its full name, exactly as in the file: `common.v1.Position`. The short form `common::Position` can also be typed or pasted.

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
