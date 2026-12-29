# UX guidelines

The user is a system engineer who knows the interface but not Protocol Buffers.

## Principles

1. **Table first.** Editing fields feels like a spreadsheet: arrow keys, Tab, copy and paste.
2. **Plain words.** Use "list" instead of `repeated`, and "retired" instead of `reserved`. The preview shows the technical form.
3. **No surprises.** Before a change that breaks compatibility, say what breaks and who is affected.
4. **Errors where they happen.** Show the error at the field, with a way to fix it.
5. **Always visible.** The open project, its branch, unsaved changes and the published version are always on screen.

## Language and layout

- English is the default. All text is translatable.
- Both left-to-right and right-to-left layouts are supported.
- Type names, field names and `.proto` text are always left to right.

## Accessibility

- Everything works with only a keyboard, and the focus is always visible.
- Text contrast is at least 4.5:1.
- Colour is never the only sign of a state.

## Example of an error

| Avoid | Use |
| --- | --- |
| Field number conflict (4) | Number 4 belonged to `old_heading`, which was deleted. Choose another number. The next free one is 5. |
