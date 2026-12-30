# 0010: PDF files are printed by the browser of the computer

**Status:** Proposed

**Context:** Each published version gets HTML, Word and PDF documents. A PDF library would be a new dependency, and it would need its own layout.

**Decision:** The tool writes the HTML and Word files itself. It starts Microsoft Edge or Google Chrome in the background to print the HTML file. Edge is a part of Windows.

**Consequences:** The PDF file looks like the HTML file. The browser runs with an empty profile and without name resolution, so it cannot use the network. A computer without these browsers gets no PDF files, and the user sees the reason.
