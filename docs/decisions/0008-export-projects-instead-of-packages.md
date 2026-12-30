# 0008: Export source projects instead of packages

**Status:** Accepted

**Context:** Programs need the ICD as a package, such as a NuGet package. The tool could build it, but it would then have to ship a compiler for each language.

**Decision:** The tool writes a small source project for each language into another Git repository. The normal tools of the language build the package there. One package contains all modules, because they share one version and use each other.

**Consequences:** The Git history shows what changed in each version, and a build server can sign and publish the package. The build needs `Grpc.Tools` or `grpcio-tools`, which a closed network must have in its package feed. A new language needs only a template.
