# Panel: Changes

**Requirements:** ICD-021, ICD-022, ICD-040

**Purpose:** see what changed since the last published version, and publish.

## Layout

Changes are grouped by impact: **Breaks existing users**, **Added** and **Documentation**. Each change names the element, with the old and new value. A selector chooses the published version or another project folder.

## Publish

A version field shows the suggested number, with **Publish** next to it.

| State | What the user sees |
| --- | --- |
| Never published | An explanation. Publishing starts the protection of numbers |
| No changes | An explanation. **Publish** is disabled |
| Unsaved changes or problems | The reason why **Publish** is disabled |
| Breaking changes | A warning that names the first number of the new version |

Publishing also creates the documents of the version (ICD-040). The panel shows that this is running, then the folder and the reason for any missing file. **Create documents again** repeats it.

After publishing, a message reminds the user to commit the project in Git and add a tag.
