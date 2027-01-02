# 0012: An ICD does not describe the system

**Status:** Accepted

**Context:** Each message had a sender, a receiver, a rate, and an exchange and a routing key of RabbitMQ. But a message can have many senders and receivers, a new receiver does not change the message, and the same ICD can be used with another broker or protocol.

**Decision:** An ICD is an information model. It describes only the messages, not the programs that use them, or how and how often they are sent. For each item it states only if it is a message that is sent or a structure. Addresses belong to the configuration of the programs.

**Consequences:** `source`, `target`, `rate_hz` and `transport` stay in `options.proto` as outdated fields, so that files of earlier versions can be opened. They are reported and not read, and the next save removes them. Programs that read them from the ICD need a configuration file. See [`examples/rabbitmq-csharp`](../../examples/rabbitmq-csharp).
