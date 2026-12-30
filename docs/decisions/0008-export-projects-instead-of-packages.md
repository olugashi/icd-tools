# 0008: Export source projects instead of packages

**Status:** Accepted

**Context:** Programs need the ICD as a package, such as a NuGet package. The tool could build it, but it would then have to ship a compiler for each language.

**Decision:** The tool writes a small source project for each language into a folder that the user chooses. The normal tools of the language build the package there. One package contains all modules, because they share one version and use each other.

**Consequences:** If the folder is in a repository, its history shows what changed in each version. A build server can sign and publish the package. The build needs `Grpc.Tools` or `grpcio-tools`, which a closed network must have in its package feed. A new language needs only a template.
