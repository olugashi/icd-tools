# Third-party software

A packaged release of icd-tools contains the following software.

| Software | License | Source |
| --- | --- | --- |
| .NET and ASP.NET Core | MIT | <https://github.com/dotnet/dotnet> |
| buf | Apache 2.0 | <https://github.com/bufbuild/buf> |
| React | MIT | <https://github.com/facebook/react> |
| MinGit 2.56.1, from Git for Windows | GPL 2.0 and others | <https://github.com/git-for-windows/git/tree/v2.56.1.windows.1> |

The license texts are in the `licenses` folder of the package, and for Git in `tools/git`.

icd-tools starts Git and buf as separate programs. They are not modified and not linked into icd-tools.
