# AGENTS.md

## Documentation

Consult the relevant project documents before making changes:

- `docs/SPEC.md`: Requirements, scope, and acceptance criteria, if present.
- `docs/system-design.md`: Approved architecture and business rules.
- `docs/project-structure.md`: Project organization and code placement.
- `GLOSSARY.md`: Ubiquitous language and domain terminology.
- `docs/context-map.md`: Bounded context boundaries and relationships.
- `docs/module-contracts.md`: Inter-module contracts and responsibilities.
- `docs/api.md`: HTTP API contracts.
- `docs/use-cases.md`: Business workflows.
- `docs/testing.md`: Testing strategy and required scenarios.

Read only the documents and sections relevant to the current task.

If authoritative documents conflict, ask for clarification rather than silently changing approved decisions.

## Coding Conventions

- Use the ubiquitous language defined in the project glossary.
- Avoid unnecessary abstractions and premature generalization.
- Organize code by architectural layer, then group related files by feature or responsibility within that layer.
- Put each top-level C# type in its own file. Give interfaces and implementations separate files.
- Validate HTTP input before running application operations. Keep request validators separate from handlers and business rules in their owning modules.
- Group related inputs in typed commands or DTOs. Keep HTTP requests, application data, domain entities, and persistence models distinct.
- Map HTTP DTOs with extension methods in the HTTP layer. Keep handlers focused on invoking operations and returning responses.
- Use the built-in DI container and dedicated registration extensions. Keep `Program.cs` focused on composing the host and pipeline.
- Separate tests into explicit `// Arrange`, `// Act`, and `// Assert` sections.
- Name tests `Function_Should_When`, such as `UpdateQuantity_ShouldUpdateQuantity_WhenQuantityIsValid`.
- Give each test one behavior and one Act operation. Prepare required entities and initial state directly during Arrange.
- Test domain rules directly with domain objects. Avoid DI containers and configuration infrastructure in domain unit tests.
- Do not add comments in code. Remove existing comments when changing code, except comments in auto-generated files and `// Arrange`, `// Act`, and `// Assert` section comments in tests.

## Git Workflow

- Verify the current branch with `git branch --show-current` before making changes and before committing. Switch to the appropriate issue branch if necessary.
- Do not commit directly to the repository's default branch or push directly to it. Submit changes through a pull request.
- Name branches `<type>/<ticket-id>-<short-description>`. Use a short, lowercase, hyphen-separated description.
- Choose a type that matches the work, such as `feat`, `fix`, `refactor`, `docs`, `chore`, `test`, `ci`, `build`, or `perf`.
- Follow `feat/1-registration` as an example. Do not use the `codex/` prefix.
- Use Conventional Commits for every PR title. Write it as the squash-merge commit subject in the form `<type>[optional scope][!]: <description>`, and summarize the whole PR.
