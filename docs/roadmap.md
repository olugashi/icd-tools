# Roadmap

Each milestone ends with a check that anyone can repeat. There are no dates.

| Milestone | Scope | Done when |
| --- | --- | --- |
| 1. Core | Load a project, read and write `.proto` | Loading, saving and loading the example gives an identical model |
| 2. Editor | Project list, module tree, field table, `.proto` preview | A system engineer defines a message without help |
| 3. Compare | Number locking, `reserved`, comparison, publish | Every breaking change in the test set is reported |
| 4. Package | Self-contained Windows executable | It starts on a clean offline machine without administrator rights |
| 5. Document | HTML, Word and PDF documents, relationship diagram | The document contains everything a reviewer needs |

## Planned companion tools

These reuse the core library and start after milestone 4:

1. **Monitor:** show live messages, decoded with the ICD, and record raw traffic.
2. **Injector:** build and send a message from a form generated from the ICD.
3. **Player:** replay recorded traffic.

The injector and player will be disabled by default. They will connect only to brokers that are explicitly marked as test environments.
