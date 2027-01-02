# 0013: The container listens on all its addresses

**Status:** Proposed

**Context:** The program has no login, so it listens only on loopback. In a container, loopback is the container itself, and the browser of the computer cannot reach it.

**Decision:** The option `--address` sets another address, and only the Docker image uses it. The Compose file publishes the port on `127.0.0.1` of the computer. The check of the `Host` and `Origin` headers stays as it is, so the program answers only as `localhost` or `127.0.0.1`. In the image, the browser that prints PDF files runs without its sandbox, which does not work in a container. It opens only files that proto-icd wrote, and cannot use the network.

**Consequences:** The installed program does not change. Someone who publishes the port on another address of the computer opens the program to programs of other computers, because they can send any `Host` header.
