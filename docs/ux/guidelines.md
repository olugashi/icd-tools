# UX guidelines

The user is a system engineer who knows the interface but not Protocol Buffers.

## Principles

1. **Table first.** Editing fields feels like a spreadsheet: arrow keys, Tab, copy and paste.
2. **Plain words.** Use "list" instead of `repeated`, and "retired" instead of `reserved`. The preview shows the technical form.
3. **No surprises.** Before a change that breaks compatibility, say what breaks and who is affected.
4. **Errors where they happen.** Show the error at the field, with a way to fix it.
5. **Always visible.** The open project, its branch, unsaved changes and the published version are always on screen.

## Language

All text is in English and is kept in one file, `src/icd-ui/src/texts.ts`.

## Accessibility

- Everything works with only a keyboard, and the focus is always visible.
- Text contrast is at least 4.5:1.
- The contrast rule holds in both light and dark colours.
- Colour is never the only sign of a state.

## Example of an error

| Avoid | Use |
| --- | --- |
| Field number conflict (4) | Number 4 belonged to `old_heading`, which was deleted. Choose another number. The next free one is 5. |
