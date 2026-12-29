# Contributing

The project is in early development. The most useful contributions now are comments on the [project format](docs/project-format.md) and the [compatibility rules](docs/compatibility.md).

## Before you start

- Open an issue before a large change, so we can agree on the approach.
- Record any change to the file format or a compatibility rule in [`docs/decisions`](docs/decisions/README.md).

The [development process](docs/development-process.md) applies to people and AI agents alike. You are responsible for everything you submit, including AI-generated code.

## Pull requests

- Keep each pull request to one topic.
- Use [Conventional Commits](https://www.conventionalcommits.org/), such as `feat: add enum editor`.
- Add tests for new behaviour. A bug fix needs a test that fails without it.
- Update the documentation in the same pull request.

## Language

Code, comments, documentation, issues and commit messages are in English. User interface text is translatable, with English as the default.

## Confidential material

Never submit a real ICD, recorded traffic, internal host names or code owned by your employer. Use invented examples, like those in `examples/`.

By contributing, you agree that your contribution is licensed under the [Apache License 2.0](LICENSE).
