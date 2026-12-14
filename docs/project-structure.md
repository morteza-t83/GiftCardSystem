# Project Structure

Status: Approved structure.

```text
src/
  GiftCardSystem.Api/
    Endpoints/
      Accounts/
      Authentication/
      Carts/
      Catalog/
      Common/
      Orders/
      Payments/
    Application/
      Carts/
      Checkout/
      Notifications/
      Orders/
      Payments/
      Registration/
    Composition/
    Infrastructure/
      Authentication/
      Notifications/
      Transactions/
  Modules/
    Identity/
      Application/
      Contracts/Registration/
      Infrastructure/
        Migrations/
        Persistence/
    Catalog/
    Purchasing/
    Payments/
    GiftCards/
    Loyalty/
      Application/
      Contracts/
      Domain/
      Infrastructure/
        Migrations/
        Persistence/
tests/
  GiftCardSystem.UnitTests/
  GiftCardSystem.IntegrationTests/
docs/
```

- Each of the six modules and the API host is one independent C# project. A module is not split into separate projects for each internal layer.
- Create module layers as needed. Group closely related files inside a layer when the group has a clear responsibility. Keep small layers flat when their files already serve one purpose.
- Contracts contains a module's public interfaces, operation inputs, shared input format constraints, and information contracts. Its domain model and persistence details belong to the module.
- Domain contains the module's rules and aggregates and does not depend on DbContext.
- Module Application implements local operations and invokes the domain model. The host's Application groups cross-module operations by feature, such as registration and notifications.
- Module Infrastructure groups DbContexts and persisted models in `Persistence`. Each module owns its migrations. ASP.NET Core Identity persists users through `IdentityUserEntity` in the Identity module's Infrastructure.
- Endpoints validates HTTP input and connects it to application operations. Domain modules own business rules and formulas.
- The transaction tool lives in the host's Infrastructure/Transactions and implements neither workflows nor business rules.
- The payment simulator belongs to Payments infrastructure. Its state table is durable, and its transactions are independent of local outcome application.
- Integration tests cover PostgreSQL behavior, shared transactions, rollback, concurrency, and recovery. Unit tests cover domain rules.

References: [context map](context-map.md), [use cases](use-cases.md), [module contracts](module-contracts.md), and [system design](system-design.md).

## HTTP requests and composition

- Keep each HTTP feature's handlers, DTOs, validators, and mapping extensions together. Simple reads can return module information contracts directly. Keep the shared validation filter and error handling in `Endpoints/Common`.
- Run request validators through ASP.NET Core endpoint filters before invoking handlers. ASP.NET Core handles JSON binding errors. Cart request validators reject nonpositive quantities after a read-only check for any higher-priority error. Purchasing still enforces quantity and cart-state invariants. Identity applies account policies such as password strength and username uniqueness.
- Keep each module's registration file in its `Infrastructure` folder. Wire modules, host services, startup migrations, and OpenAPI in `Composition`. Use scoped lifetimes for DbContexts, the shared connection, and the operations that use them.
