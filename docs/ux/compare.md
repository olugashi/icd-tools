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
| No changes | An explanation. There is no version field, because there is nothing to publish |
| Unsaved changes | **Save and publish** does both |
| Problems | The reason why **Publish** is disabled |
| Breaking changes | A warning that names the lowest possible version |

Publishing also creates the documents of the version (ICD-040). The panel shows that this is running, then the folder and the reason for any missing file. If a file is missing, **Create documents again** repeats it, until something changes.

After publishing, a message confirms the version.
