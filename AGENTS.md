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

## Git Workflow

- Name branches `<type>/<ticket-id>-<short-description>`. Use a short, lowercase, hyphen-separated description.
- Choose a type that matches the work, such as `feat`, `fix`, `refactor`, `docs`, `chore`, `test`, `ci`, `build`, or `perf`.
- Follow `feat/1-registration` as an example. Do not use the `codex/` prefix.
