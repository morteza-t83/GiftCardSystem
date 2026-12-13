# Project Structure

Status: Approved structure. Identity and Loyalty are implemented for the account slice.

```text
src/
  GiftCardSystem.Api/
    Endpoints/
      Requests/
      Responses/
      Validation/
      Mapping/
    Application/
      Notifications/
      Workflows/
    Composition/
    Infrastructure/Transactions/
    OpenApi/
  Modules/
    Identity/
    Catalog/
    Purchasing/
    Payments/
    GiftCards/
    Loyalty/
tests/
  GiftCardSystem.UnitTests/
  GiftCardSystem.IntegrationTests/
docs/
```

- Each of the six modules and the API host is one independent C# project. A module is not split into separate projects for each internal layer.
- Create Contracts, Domain, Application, and Infrastructure folders only where needed. Configuration-based Catalog does not require a DbContext or empty layers for symmetry.
- Contracts contains a module's public interfaces, operation inputs, shared input format constraints, and information contracts. Its domain model and persistence details belong to the module.
- Domain contains the module's rules and aggregates and does not depend on DbContext.
- Application implements local module operations and invokes the domain model. Cross-module workflows live in the host's Application/Workflows.
- Infrastructure contains the module's persistence models, EF Core mappings, DbContext, and infrastructure implementations.
- Endpoints connects HTTP inputs and outputs to application operations; it is not the location for business formulas or business validation.
- The transaction tool lives in the host's Infrastructure/Transactions and implements neither workflows nor business rules.
- The payment simulator belongs to Payments infrastructure. Its state table is durable, and its transactions are independent of local outcome application.
- Integration tests cover PostgreSQL behavior, shared transactions, rollback, concurrency, and recovery. Unit tests cover domain rules.

References: [context map](context-map.md), [use cases](use-cases.md), [module contracts](module-contracts.md), and [system design](system-design.md).

## HTTP requests and composition

- Place HTTP inputs in `Endpoints/Requests` and HTTP-specific outputs in `Endpoints/Responses`. Simple reads can return module information contracts directly. Put HTTP conversion extensions in `Endpoints/Mapping`.
- Use ASP.NET Core endpoint filters to run the request validators in `Endpoints/Validation` before invoking handlers. This lets each endpoint return the approved error code and status, including 401 for invalid login credentials. ASP.NET Core handles JSON binding errors. Identity applies account policies such as password strength and username uniqueness.
- Keep each module's service registrations in its `Infrastructure` registration file. Compose them with host service registrations in `Composition`. Use scoped lifetimes for DbContexts, the shared connection, and the workflows that use them. Put the API documentation setup in `OpenApi`.
