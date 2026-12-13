# System Design

Status: Finalized and approved. Implementation has not started.

This document defines the approved architecture and business rules. The [domain glossary](../GLOSSARY.md) is authoritative for terminology. Detailed responsibilities and interfaces are documented in the [context map](context-map.md), [module contracts](module-contracts.md), [use cases](use-cases.md), [project structure](project-structure.md), [API](api.md), and [testing strategy](testing.md).

## Scope and assignment basis

The system is an API-only gift card store supporting registration and login, a catalog, multiple independent carts, orders, simulated payment, card issuance and viewing, receipt confirmation, and loyalty points.

Cards are digital cards belonging to our own store. The system generates their codes; it does not resell stocked third-party codes or obtain cards from a supplier after payment.

Card-credit spending, guest checkout, refunds and cancellation after successful payment, card renewal or reactivation, an administration panel or administrator role, and a frontend are outside scope. Scheduled background processing, queues, and a general-purpose idempotency framework are not part of the design. Identity scope is registration, login, and setting an optional notification email; password recovery and email-verification features have not been added.

The original [assignment](assignment.md) remains unchanged. Payment uses a simulator. Development readiness email is delivered over SMTP to local Mailpit for capture. This choice does not establish that the instructor accepts simulation as sufficient for the assignment's online-payment requirement.

## Bounded contexts and aggregate boundaries

| Context | Responsibility | Model boundary |
| --- | --- | --- |
| Identity | Accounts, username/password login, optional email | Account management using core ASP.NET Core Identity services; no shared Identity model in other modules |
| Catalog | Preset amounts and custom-amount rules | Configuration and validation; no aggregate or DbContext created just for symmetry |
| Purchasing | Carts, orders, fees, discount cap, final price | Cart with its items and Order with its fixed purchase items are separate aggregates |
| Payments | Order payment attempts and outcomes | OrderPayment is the root containing the order's PaymentAttempt records |
| GiftCards | Issuance, codes, validity, receipt confirmation | GiftCardIssuance is the root containing all cards for one order and the collection's receipt confirmation |
| Loyalty | Balance, point value, earning, reservation, consumption | One LoyaltyAccount root per user, controlling its balance and reservations |

Aggregate roots enforce changes to their members. Separate database tables do not imply independent aggregates. In particular:

- Catalog options are not members of an Order aggregate.
- Cart and payment attempts are outside the Order aggregate.
- GiftCardIssuance references its order by identifier; the order stays in Purchasing.
- Orders are not inside LoyaltyAccount; each reservation references its payment attempt.
- Cross-context communication uses identifiers and information contracts, not mutable aggregates, EF entities, or DbContexts.
- Card face value, payable amount, point count, card quantity, and card code are distinct domain values.
- Local rules remain in their owning modules even when a use case changes several aggregates in one transaction.

## Amounts, quantities, and pricing

| Subject | Rule |
| --- | --- |
| Preset face values | 100,000; 200,000; 500,000; 1,000,000; 2,000,000; 5,000,000 toman |
| Custom face value | 10,000 through 10,000,000 toman, inclusive, in increments of 1,000 |
| Quantity | A positive integer per item; at most 30 cards in total per cart and order |
| Equal amounts | Combine into one item with a larger quantity; issue a distinct code for each unit |
| Fee | 5% of each card's face value, with no minimum or maximum fee |
| Discount | The user chooses points to spend; each point is worth 100 toman; discount cannot exceed 50% of total face value plus fees |
| Issued credit | Discount does not reduce a card's face value |
| Earned points | Floor of the amount actually paid, including fees and after discount, divided by 5,000 |

Toman is the only monetary unit in the system. Monetary amounts use whole toman, and quantities and points are integers. Monetary identifiers in code, configuration, and contracts must be currency-independent. The allowed face-value increments make fees whole toman as well. Calculations must not rely on floating-point approximation.

Purchasing calculates face-value totals, fees, the discount cap, and the final payable amount. Loyalty calculates the discount corresponding to points and the number of earned points. The workflow layer transfers results rather than executing these formulas.

The 50% cap is a maximum, not a requirement to discount exactly half. Spending is also limited by the user's available points. Points are not spent automatically.

### Approved numerical examples

| Example | Result |
| --- | --- |
| Custom amounts 10,000; 11,000; 370,000; 10,000,000 | Valid |
| Custom amounts 9,000; 10,500; 10,001,000 | Invalid: below minimum, wrong increment, above maximum, respectively |
| A 500,000-toman card | 25,000 fee; 525,000 before discount |
| Maximum discount on that 525,000-toman order | 262,500; payable amount is 262,500 if enough points are spent |
| Spend 25 points | 2,500-toman discount, subject to balance and cap |
| Spend 100 points on the 525,000-toman order | 10,000 discount; 515,000 paid; 103 points earned after receipt confirmation |
| A 525,000-toman order with 125,000 discount | 400,000 actually paid; this is the earning basis |
| Pay 400,000 | Earn 80 points, worth 8,000 of future discount |
| Pay 12,000 | Earn 2 points; the 2,000 remainder does not carry forward |
| A paid amount below 5,000 | Earn 0 points under the earning formula |
| Balance 100, with 80 reserved | 20 available for a new reservation |
| Three 100,000-toman cards | Three distinct cards and codes |
| Three cards of one amount and two of another | Five cards toward the total limit of 30 |
| A 10,000-toman card, including fee | Total 10,500; discount cap 5,250; 52 points discount 5,200 and are permitted, while 53 points are not |

## Carts and orders

- A user may have multiple carts. Checkout processes exactly one cart; it does not merge multiple carts into one order. Other carts remain unchanged.
- Checkout creates or reuses the appropriate order and records a payment attempt and any required reservation in one short local transaction.
- An order's items, fee, chosen points, monetary discount, and final amount are fixed once recorded. Later catalog or pricing changes do not change existing orders.
- Failed payment does not discard cart selections. If purchase contents and discount are unchanged, the unpaid order can be reused. Changed contents or discount require cancelling the previous unpaid order and creating a replacement during Checkout.
- While an attempt has no definitively recorded local outcome, adding, removing, or changing the originating cart's items is prohibited. A new attempt or replacement order for that cart is also prohibited.
- Other carts remain independent and may be checked out using points not reserved elsewhere.
- Definitive failure, successfully recorded with reservation release, permits editing again.
- The first successful local application of payment deletes the originating Cart and cascades to its items. Order and Payment Attempt history survive. The Order retains its original Cart ID as historical data. Reconciliation replay can lock the Order and check the recorded Payment Attempt after the Cart is gone.
- The migration removes the Order-to-Cart foreign key and keeps existing Cart rows. A Cart used under the previous behavior may already contain another purchase's selections.
- After payment succeeds, the order cannot be cancelled or refunded. If issuance fails, the same paid order remains eligible for issuance retry.

## States and transitions

| Model | States and transitions |
| --- | --- |
| Order | AwaitingPayment -> Paid -> AwaitingReceiptConfirmation -> Completed. AwaitingPayment may become Cancelled only through the approved replacement rules, with no unresolved payment |
| PaymentAttempt | Pending -> Succeeded or Failed; both outcomes are terminal. Retry creates a new attempt |
| Point reservation | Reserved -> Consumed or Released; both outcomes are terminal and replay is ineffective |
| Issuance | Before success, no collection exists. Successful issuance creates the collection and all cards together; no stored Pending issuance state |
| Receipt confirmation | Unconfirmed -> Confirmed; repeating confirmation does not change the result |
| Card | Active before expiration; Expired from the expiration instant onward; no renewal or reactivation |

Payment failure leaves the order AwaitingPayment. Issuance failure leaves it Paid. Card expiration does not change a completed order and does not prevent late receipt confirmation or awarding the purchase's points.

Order and payment statuses use strongly typed enums with explicit numeric values. PostgreSQL stores those values as integers. HTTP responses serialize the enum names as strings.

| Persisted status | Numeric values |
| --- | --- |
| Order | AwaitingPayment = 0, Paid = 1 |
| Payment Attempt and simulated payment | Pending = 0, Succeeded = 1, Failed = 2 |

Keep assigned values stable. The status migrations convert existing rows from enum names to their corresponding integer values.

## Loyalty lifecycle

- Registration atomically creates the Identity user and a zero-balance loyalty account. The account already exists for subsequent row locking; it is not lazily created during point operations.
- Points never expire. Fractional points are not awarded, and earning remainders do not carry to later purchases.
- A price quote checks the buyer's current available points without creating a reservation or commitment. Checkout checks available points again under the approved locks.
- Starting payment reserves selected points. Local recording of success consumes them; local recording of definitive failure releases them. Unknown outcomes retain the reservation.
- Each retry requires a new reservation against current available points. If balance is insufficient, payment does not start and the old order's amount does not change. Reducing the discount requires a replacement order.
- Purchase points are awarded once, as a whole, only after the buyer explicitly confirms receipt of all cards.
- Available points equal balance minus active reservations. Consuming a reservation reduces balance and reserved points; releasing it only returns the points to availability.

## Issuance, delivery, and card security

- After payment success commits locally, the workflow immediately tries issuance in a separate transaction. No queue or background worker is involved. Failure leaves payment successful and the order Paid; an explicit API retries issuance.
- At most one GiftCardIssuance exists per order, enforced by a unique order identifier. The collection, all cards, and the order transition commit atomically.
- Repeating issuance returns the same cards and codes. It does not create new cards or move a completed order backward.
- Each code is a UUIDv4 produced by Guid.NewGuid(), stored directly in a PostgreSQL UUID column with a uniqueness constraint. A collision requires a fresh code.
- A code is visible only to the authenticated order owner. Knowing an order or card identifier does not grant access.
- Codes do not appear in URLs, email notifications, logs, or error details. They are neither encryption keys nor login tokens.
- Direct database readers can see stored card codes. Separate encryption and key management were not selected for this assignment, whose scope excludes real card-credit spending.
- Issue and expiration timestamps are stored in UTC. Expiration is one Gregorian calendar year after issuance. Status is computed from the current time: Active before expiration, Expired when current time is greater than or equal to expiration.
- Time is controllable in tests. No scheduled process updates a stored Active/Expired flag.
- Delivery means the issued cards can be viewed through the owner's order API. Receipt confirmation is a separate explicit authenticated action for the whole order. Reading cards or opening a notification link does not confirm receipt.
- If an optional email is configured, issuance sends a readiness email with an absolute Order link to local Mailpit over SMTP in Development. The code is not included. Notification failure is not retried automatically or manually and does not block viewing, confirmation, or points.
- Late receipt confirmation can award points even after card expiration, but cannot extend or reactivate the cards.

## Atomic transaction boundaries

| Short transaction | Changes committed together |
| --- | --- |
| Registration | Identity user and zero-balance loyalty account |
| Checkout | New/reused/replacement order, new payment attempt, required reservation |
| Record successful payment | Attempt outcome, reservation consumption, order state, deletion of the originating Cart and its items |
| Record failed payment | Attempt outcome and reservation release; cart editing becomes permitted |
| Issue cards | Issuance collection, every card, order awaiting receipt confirmation |
| Confirm receipt | Collection confirmation, point award, order completion |

When no points are spent, payment initiation and outcome application do not require a loyalty mutation.

Participating independent DbContexts share one DbConnection and DbTransaction, enlisting through EF Core's UseTransaction mechanism. Modules may save their changes within that transaction; the transaction coordinator commits once. Each module still accesses only its own data.

The coordinator is deliberately small: it manages transaction start, commit, and rollback. It implements neither workflows nor business rules. Cross-module application workflows call module interfaces and branch on their results; formulas and validation stay in their owners.

The entire purchase is not one long transaction. The simulator call occurs after Checkout commits, issuance after payment-outcome commit, and notification outside database transactions. A later failure does not roll back an earlier commit or the simulator's independent outcome.

## Concurrency

Acquire needed locks in this fixed order: **Cart, Order, OrderPayment, LoyaltyAccount**. Each operation takes only the locks it needs and rechecks state after acquiring them.

| Operation | Coordination point |
| --- | --- |
| Edit cart; create/replace order; start payment | Originating cart row, then other required rows in the fixed order |
| Apply payment outcome | Cart, Order, OrderPayment, and LoyaltyAccount when points change |
| Issue cards | Order row through Purchasing; unique OrderId on issuance |
| Confirm receipt | Order, then LoyaltyAccount; prior confirmation prevents another award |
| Change points | LoyaltyAccount row; check availability after obtaining the lock |
| Start simulator payment | Atomic insert-or-retrieve under unique PaymentAttemptId |

Locks are not held while awaiting an external service or the user's simulated outcome choice. The logical prohibition on editing a cart while payment is pending is not a long-lived database lock.

Initial OrderPayment creation is protected by the cart/order locks; a missing payment row must not allow duplicate creation. Competing operations on the same loyalty account wait and then see current balance; other users' accounts are independent.

Fixed ordering reduces deadlock risk; transaction errors must still roll back the whole affected operation. Concurrent duplicate outcomes, issuance, and receipt confirmations must not duplicate financial effects, cards, or points.

## Payment simulator and recovery

- Retain a small record for each local attempt: related order, attempt/payment identifier, amount, and state. No additional sensitive gateway information is required.
- The repeatable-start key is PaymentAttemptId, not OrderId. A new attempt for the same order gets a new identifier; retrying the same start does not create another simulated payment.
- The simulator persists its state in a separate table in the same PostgreSQL database and commits in an independent transaction. It belongs to Payments infrastructure, not a new bounded context.
- Concurrent starts with the same identifier and amount atomically return the same record and current outcome. A different amount for that identifier is rejected without changing the existing record. A prior outcome is never reset.
- Persistence, not an in-memory lock, provides the guarantee across application restarts. No generic request/response store or general-purpose idempotency framework is introduced.
- Choosing Succeeded or Failed through the simulator API changes only its independent state. Until a choice is made, the result remains pending.
- A separate reconcile request reads the simulator outcome and applies its local effects. If successful local recording commits, immediate issuance is attempted.
- An unknown result, lost response, disconnection, failure to return from a gateway, or passage of time alone is not a definitive failure. Reservations and the cart-edit restriction remain.
- Reconciliation is explicitly requested through the API; no periodic poller runs.
- Recover incomplete start by starting with the same persisted identifier and amount, then querying. Recover a failed local commit by reading the same durable outcome again. Neither creates a new local attempt or reservation.
- Duplicate application returns the recorded outcome without repeating point, order, or cart effects. A terminal local outcome is not changed to the opposite result.
- If the Checkout response is lost, the user's order and attempt APIs expose the existing attempt for recovery.
- Simulator state survives local rollback and application restart; integration tests must prove both.

## Architecture and project organization

The application is a modular monolith using C#, .NET 10, ASP.NET Core 10, EF Core 10, and Npgsql's EF Core provider 10. PostgreSQL runs through Docker Compose. Exact patch versions and runtime settings are fixed during implementation.

Each data-owning module has an independent DbContext and schema in the shared database. Catalog currently has no persistent data. Separate contexts and schemas preserve ownership; a small shared transaction facility supports the current finite set of atomic workflows.

The API host composes the six modules. Cross-module workflows belong to its application layer, and the transaction tool belongs to its infrastructure. Each module is one C# project; internal layers are folders created only as needed. The domain model does not depend on DbContext. There are two test projects, unit and integration, with no third API/end-to-end project.

## API and identity

Catalog is public, as are registration and login. Carts, orders, payment attempts, card access, loyalty data, and the simulator endpoint require authentication and ownership checks.

Core ASP.NET Core Identity services manage accounts and passwords. Login uses username and password. Email is optional and is used only for notifications; it is not a login prerequisite.

A bearer token is valid for one hour. The user logs in again after expiration; no token-refresh flow is added. Actor identity comes from a validated token, not a client-supplied UserId. Identity models remain within the Identity module.

The finalized [API contract](api.md) specifies routes, HTTP outcomes, inputs, and examples. Missing or foreign-owned resources return 404, unauthenticated requests 401, invalid inputs 400, and state conflicts 409. Unexpected errors disclose no internal details.

No frontend or separate pre-payment order-creation API is required. A quote is informational, not a point reservation or guarantee of later availability.

## Testing and assignment traceability

The [testing strategy](testing.md) is finalized. No implementation or test execution is claimed by these documents.

| Assignment expectation | Design and verification coverage |
| --- | --- |
| Ubiquitous language and bounded contexts | Authoritative glossary and context map |
| Aggregate boundaries and contracts | Model table and module contracts |
| States and transitions for ordering, payment, issuance, loyalty | State table and use-case rules |
| Rules reflected in behavior | Pricing, discount cap, reservation, award timing, atomic issuance, expiration, receipt confirmation |
| Meaningful rule and error tests | Domain unit tests and use-case failure paths |
| Replaceable infrastructure | Payment simulator and local Mailpit SMTP adapter behind replaceable interfaces |
| Atomicity and recovery | PostgreSQL integration tests for commit, rollback after partial saves, concurrent connections, and restart |
| Ownership and code security | Authentication, foreign-resource 404, and no card codes in URLs, notifications, or logs |

## Technical references

- [Official .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).
- [Npgsql EF Core provider 10 release notes](https://www.npgsql.org/efcore/release-notes/10.0.html).
- [Guid.NewGuid documentation](https://learn.microsoft.com/en-us/dotnet/api/system.guid.newguid?view=net-8.0): UUIDv4 has 122 random bits and is not a substitute for a cryptographic key generator.
- [PostgreSQL locking documentation](https://www.postgresql.org/docs/current/explicit-locking.html).

The system design, contracts, examples, and testing requirements are finalized and user-approved. Implementation and specification generation remain separate subsequent steps.
