# Context Map

Status: Finalized.

References: [system design](system-design.md), [domain glossary](../GLOSSARY.md), and [module contracts](module-contracts.md).

## Boundaries and ownership

| Bounded context | Owned concepts and rules | Information or operations exposed at the boundary |
| --- | --- | --- |
| Identity | Account, username and password, optional email | Authenticated user identity |
| Catalog | Preset amounts and custom-amount rules | Catalog options and amount validation |
| Purchasing | Carts and items, orders and fixed order items, fees, discount cap, final price | Fixed order details and payable amount; order and cart transitions |
| Payments | OrderPayment and its payment attempts | Starting and tracking attempts; verified payment outcome |
| GiftCards | GiftCardIssuance, cards and codes, receipt confirmation, expiration | Issuance outcome; owner-only card access; receipt confirmation |
| Loyalty | Loyalty account, balance, reservations, point value and earning | Point-to-discount conversion; reserving, consuming, releasing, and awarding purchase points once |

## Information flow

These relationships describe domain information requirements and direction. They do not permit direct access to another module's tables or implementation. The application-level workflow layer calls public interfaces and transfers their outputs.

| Supplier | Consumer within the workflow | Information |
| --- | --- | --- |
| Identity | Authenticated use cases | User identifier for resource-ownership checks |
| Catalog | Purchasing | Whether the selected card amount is valid |
| Loyalty | Purchasing | Discount corresponding to the chosen points; Purchasing still calculates and enforces the cap |
| Purchasing | Payments | Payable order and its fixed amount |
| Payments | Purchasing and Loyalty | Definitive outcome for order state and reservation consumption or release |
| Purchasing | GiftCards | Paid order and fixed details of the cards to issue |
| GiftCards | Purchasing | Successful issuance, allowing the order to await receipt confirmation |
| GiftCards | Purchasing and Loyalty | Receipt confirmation, allowing order completion and point award |
| Purchasing | Loyalty | The order's actual paid amount for earning points after receipt confirmation |

## Coordination and dependencies

- Cross-module use cases live in the application's workflow layer. This layer is not another bounded context and has no separate domain model.
- Workflows call public module interfaces. Business formulas and validation remain in their owning modules.
- The transaction coordinator is only a transaction-management tool; it does not implement workflows or business rules.
- Mutable domain aggregates and persistence entities do not cross module boundaries. Contracts transfer the required information.
- Each module manages its data through its own DbContext and schema. Sharing a transaction does not authorize direct access to another schema.
- The payment and email simulators are replaceable infrastructure, not additional bounded contexts.
- Catalog currently reads configuration; it does not need a DbContext merely for symmetry.
- Communication is synchronous and direct. A message broker, event bus, and distributed transactions are outside the approved design.

## Related documents

[Module contracts](module-contracts.md), [use cases](use-cases.md), [project structure](project-structure.md), [API](api.md), and [testing](testing.md) complete the model. Start with the [system design](system-design.md).
