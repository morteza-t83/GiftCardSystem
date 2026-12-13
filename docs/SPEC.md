# Gift Card System Specification

## Problem Statement

A buyer needs to purchase digital gift cards for the store, keep separate purchases in independent carts, and know the total cost before starting payment. If the payment response is lost, the buyer needs to find and recover the same Payment Attempt. Once cards are issued, the buyer needs private access to their codes and a way to confirm receipt and earn Loyalty Points for future purchases.

## Solution

Provide an HTTP API for account access, catalog browsing, cart management, price quotes, Checkout, simulated payment, Gift Card Issuance, Receipt Confirmation, and Loyalty. Checkout records an Order with fixed items and amounts and starts a trackable Payment Attempt. The buyer selects a simulated outcome and reconciles it through a separate request. Successful payment triggers immediate issuance. The buyer views cards through their Order, explicitly confirms receipt of the collection, and earns points based on the amount actually paid.

## User Stories

1. As a visitor, I want to browse preset Gift Card Amounts and custom amount rules, so that I can choose a suitable face value before registering.
2. As a visitor, I want to register with a username and password, so that I can own carts and orders.
3. As a new user, I want a zero-balance Loyalty Account created with my registration, so that it is ready for my first purchase.
4. As a user, I want to log in with my username and password, so that I can access my purchases without providing an email address.
5. As a user, I want a bearer token valid for one hour, so that I can make authenticated requests during that period.
6. As a user, I want to view my account and set or remove my notification email, so that I can choose whether to receive readiness notifications.
7. As a buyer, I want to create and view multiple independent carts, so that I can prepare separate purchases.
8. As a buyer, I want to add cards with preset or valid custom amounts, so that I can choose the face values I need.
9. As a buyer, I want additions of the same Gift Card Amount to combine into one item, so that I can manage its total quantity in one place.
10. As a buyer, I want to change an item's quantity or remove it, so that I can adjust my purchase before paying.
11. As a buyer, I want invalid amounts and quantities rejected, so that my cart contains only purchasable items.
12. As a buyer, I want the API to enforce the 30-card total per cart, so that I can tell when a purchase reaches its limit.
13. As a buyer, I want a quote that shows face-value total, fee, Loyalty Discount, and Payable Amount, so that I can review the cost before Checkout.
14. As a buyer, I want to choose how many Loyalty Points to spend, including zero, so that I can decide how much balance to keep for later.
15. As a buyer, I want to see my balance, reserved points, and available points, so that I can tell how many points I can spend on another purchase.
16. As a buyer, I want a quote without a Point Reservation, so that I can explore prices while keeping my points available.
17. As a buyer, I want Checkout to enforce the discount cap and recheck available points, so that the discount is valid when payment starts.
18. As a buyer, I want Checkout for one cart to return an Order and a Payment Attempt, so that I can pay for that cart and track the attempt.
19. As a buyer, I want my Order to preserve its items, fees, discount, and Payable Amount, so that later catalog or pricing changes cannot alter what I agreed to pay.
20. As a buyer, I want points selected at Checkout reserved for that Payment Attempt, so that a second purchase cannot spend those same points.
21. As a buyer, I want a cart with unresolved payment protected from edits and duplicate Checkout, so that the purchase being paid for stays consistent.
22. As a buyer, I want to use my other carts while one payment is pending, so that I can make independent purchases with my available points.
23. As a buyer, I want to list my Orders and inspect an attempt's local state, so that I can find and track an in-progress purchase.
24. As a buyer, I want to select success or failure for my own simulated payment, so that I can exercise either outcome.
25. As a buyer, I want to request reconciliation for the same attempt, so that the recorded simulator outcome can be applied to my purchase.
26. As a buyer, I want to recover the existing attempt after a lost response or restart, so that I can continue without creating another simulated payment.
27. As a buyer, I want an unknown outcome to stay pending, so that my cart and points are protected until the outcome is known and recorded.
28. As a buyer, I want definitive failure to release reserved points and reopen the cart for edits, so that I can try again with my selections intact.
29. As a buyer, I want to retry an unchanged purchase on the same Order with a new attempt, so that I can track both attempts against that purchase.
30. As a buyer, I want changes to an unpaid purchase's items or discount to produce a replacement Order after definitive failure, so that I can track the original purchase terms and pay the revised amount.
31. As a buyer, I want the first recorded success to consume reserved points and delete the originating Cart, so that I can start another purchase with a new Cart.
32. As a buyer, I want repeated reconciliation to report the recorded outcome, so that retrying a request cannot consume extra points or affect another Cart.
33. As a buyer, I want all cards issued together after payment with a distinct code per unit and the face value I chose, so that I receive the complete purchase even when I apply a discount.
34. As a buyer, I want the API to report a successful payment even if issuance fails, so that I know I can retry issuance on the paid Order.
35. As a buyer, I want repeated issuance to return the same collection, so that I can recover the card details without generating new codes.
36. As a buyer, I want only my authenticated account to be able to retrieve my codes, so that someone who knows an Order identifier cannot see them.
37. As a buyer with a configured email, I want a readiness email with an Order link captured by Mailpit, so that I can find where to view my cards.
38. As a buyer, I want to view my cards even if notification fails, so that I can access the purchase through my Order.
39. As a buyer, I want to see when each Gift Card expires, so that I can understand its validity period.
40. As a buyer, I want to explicitly confirm receipt of the entire collection, so that I can acknowledge delivery and complete the Order.
41. As a buyer, I want to earn whole Loyalty Points once based on what I paid after the discount, so that I can use them on a later purchase.
42. As a buyer, I want repeated Receipt Confirmation to return the recorded result, so that I can retry safely after losing a response.
43. As a buyer, I want to confirm receipt even after the cards expire, so that I can complete the purchase and earn its points.
44. As a buyer, I want earned Loyalty Points to stay available until spent, so that I can save them for later purchases.
45. As an API client developer, I want stable error codes and readable messages, so that I can distinguish invalid input, authentication failures, missing resources, and state conflicts.

## Implementation Decisions

### Architecture and ownership

- Build a modular monolith with C#, .NET 10, ASP.NET Core 10, EF Core 10, and Npgsql's EF Core provider 10. Run PostgreSQL through Docker Compose. Determine exact patch versions and runtime settings during implementation.
- Use one C# project for each module and one for the API host. The host composes modules and runs cross-module workflows through public information contracts. Keep formulas and validation in their owning modules. Each data-owning module uses its own DbContext and schema in the shared database. Domain models are independent of DbContext. Transfer identifiers and information models at module boundaries.

| Module | Ownership and model |
| --- | --- |
| Identity | Core ASP.NET Core Identity services for account management and username/password login. Identity models stay inside the module. |
| Catalog | Configuration-backed preset amounts and amount validation. |
| Purchasing | Separate Cart and Order aggregates, each owning its items. Owns pricing, the discount cap, and order and cart transitions. |
| Payments | One Order Payment aggregate per Order, containing its Payment Attempts. Owns attempt lifecycle and verified outcomes. The durable simulator belongs to Payments infrastructure. |
| GiftCards | One Gift Card Issuance aggregate per issued Order, containing its cards and collection-wide Receipt Confirmation. Owns code generation and validity. |
| Loyalty | One Loyalty Account aggregate per user, controlling balance and reservations keyed to Payment Attempt. Owns point conversion, reservation, consumption, release, and earning. |

### Account, cart, pricing, and loyalty

- Registration creates the Identity user and zero-balance Loyalty Account atomically. Use a one-hour bearer token and require login again after expiration. Derive actor identity from the validated token and enforce ownership separately. Email is optional and used for readiness notifications.
- Offer preset Gift Card Amounts of 100,000, 200,000, 500,000, 1,000,000, 2,000,000, and 5,000,000 toman. Accept custom amounts from 10,000 through 10,000,000 toman inclusive in increments of 1,000.
- Require positive whole item quantities and at most 30 cards total per Cart and Order. Adding an equal amount increases the existing item's quantity. Setting quantity accepts a higher or lower positive value within the total limit. Changing a Gift Card Amount uses removal and addition.
- Calculate a fee of 5% of face value and a Loyalty Discount of 100 toman per chosen whole point. The discount ceiling is 50% of total face value plus fees. Payable Amount equals total face value plus fees minus the discount. Use exact arithmetic in whole toman and preserve the cards' face values. For example, a 10,000-toman card costs 10,500 with its fee. The 5,250-toman cap permits 52 points when the buyer has at least 52 available and rejects 53.
- A quote validates the selected point count against the buyer's current available points and calculates the price without creating an Order or Point Reservation. Checkout rechecks the protected cart and available balance. Persist the Order's items, fee, points selected, discount, and Payable Amount as fixed terms.
- Available points equal balance minus active reservations. Consumption decreases both balance and reserved points. Release reduces reserved points and restores availability. On new Receipt Confirmation, award the floor of actual paid toman divided by 5,000. Points have no expiration and earning remainders do not carry forward.

### Checkout, payment, and recovery

- Checkout handles one cart. In one local transaction, create or reuse the appropriate Order, record a new pending Payment Attempt, and reserve any selected points. Start the simulator only after commit. A failed local transaction rolls back every change, including any order cancellation made for a replacement.
- An unresolved attempt blocks edits, replacement, and another attempt on the originating Cart. Definitive failure leaves the Order `AwaitingPayment`, releases its reservation, and permits cart edits. Retry unchanged terms using the same Order with a new Payment Attempt and a fresh availability check. Changed items or discount require cancelling the previous unpaid Order and creating a replacement atomically. Retain earlier Orders and attempts for tracking.
- Persist a small attempt record with its identifier, Order, amount, and state. Key simulator start by `PaymentAttemptId` and use the persisted amount. An atomic insert-or-retrieve under a unique identifier returns the same simulator record and current state for repeat starts with the same amount. Reject a different amount for that identifier. A separate PostgreSQL table and independent commit preserve the simulator outcome across application restart and local rollback.
- The outcome selection endpoint records only the independent simulator state. It accepts success or failure, leaves a repeated identical terminal selection ineffective, and rejects an opposite terminal selection. Until selection, the simulator outcome remains pending.
- Reconciliation of an incomplete start repeats the start with the persisted identifier and amount, then queries that attempt. Verify the returned identifier and amount before applying a definitive outcome. Unknown outcomes, disconnections, lost responses, and elapsed time retain the pending attempt, reservation, and cart edit restriction.
- Apply a definitive outcome in a short local transaction. Success records the attempt and Order states, consumes the reservation, and deletes the originating Cart and its items. The Order retains the originating Cart ID and its immutable purchase details. Payment Attempts remain available through the Order. Failure records the attempt state, releases the reservation, and permits cart editing. A persisted terminal outcome is replay-safe, including after the originating Cart is deleted. If the local transaction fails, reconcile the same attempt against the durable simulator outcome. A zero-point Checkout and its outcome require no loyalty mutation.

### Issuance, notification, and receipt

- After successful local payment commits, immediately attempt issuance in a separate transaction. The collection, all cards, and the transition to `AwaitingReceiptConfirmation` commit together. Until successful issuance there is no stored collection. A unique Order identifier enforces at most one collection per Order. Failure leaves the Order `Paid` and eligible for explicit retry. Repeated issuance returns the existing collection and preserves the Order's current state.
- Generate a UUIDv4 per card with `Guid.NewGuid()`, store it in a unique PostgreSQL UUID column, and generate a fresh code on collision. Codes are returned only in authorized Order detail and issuance responses. Keep them out of URLs, notifications, logs, and errors.
- Store issue and expiration timestamps in UTC. Calculate expiration one Gregorian calendar year from issuance. Use controllable current time to derive `Active` before expiration and `Expired` at or after the boundary.
- After successful issuance, if the user has configured email, send a readiness email with an absolute Order link over SMTP to local Mailpit in Development. Run it outside the database transaction. A notification failure leaves issuance and access intact and has no retry.
- The owner explicitly confirms receipt of the whole collection after issuance. Viewing the Order or opening the notification link leaves receipt unconfirmed. Confirmation, the point award, and Order completion commit atomically. Replay returns the existing confirmation without another award. Expiration permits late confirmation and leaves card validity unchanged.

### States and coordination

| Model | Allowed progression |
| --- | --- |
| Order | `AwaitingPayment` → `Paid` → `AwaitingReceiptConfirmation` → `Completed`. An unpaid Order may move from `AwaitingPayment` to `Cancelled` under the replacement rule after definitive failure. |
| Payment Attempt | `Pending` → `Succeeded` or `Failed`. Both outcomes are terminal. |
| Point Reservation | `Reserved` → `Consumed` or `Released`. Both outcomes are terminal. |
| Gift Card Issuance | Absent until the collection and all cards commit together. |
| Receipt Confirmation | Unconfirmed → confirmed, with repeated confirmation returning the existing result. |
| Gift Card | `Active` → `Expired`, derived from time. |

- Enlist independent DbContexts in a shared DbConnection and DbTransaction through EF Core's `UseTransaction`. Modules save their own changes. The coordinator handles transaction start, commit, and rollback. Workflows orchestrate public module calls.
- Lock the needed rows in the order Cart → Order → OrderPayment → LoyaltyAccount and recheck state after acquiring the locks. Use the originating Cart lock for edits and Checkout. Initial Order Payment creation is protected by Cart and Order locks. Lock the Order for issuance and the Order then Loyalty Account for receipt confirmation. Serialize point availability checks under the account lock.
- Apply the shared transaction to registration, Checkout, local payment success or failure, issuance, and Receipt Confirmation as distinct units of work. Simulator calls and notifications run outside those locks and transactions.

### HTTP behavior

- Catalog, registration, and login are public. Account, Cart, Order, Payment Attempt, simulator outcome selection, Gift Card, and Loyalty operations require authentication and applicable ownership checks. Use 400 for invalid input, 401 for failed authentication, 404 for missing or foreign-owned resources, 409 for state conflicts, and 500 for unexpected errors. Return a stable error code and a readable message without internal details.
- Use 201 for registration, cart creation, and normal Checkout. Use 200 for login, reads, quotes, adding items, reconciliation, issuance, and Receipt Confirmation. Email and quantity updates and item deletion may return 204. Use whole-toman JSON amounts, integer quantities and points, string identifiers and states, and ISO 8601 UTC timestamps.
- When local Checkout commits but the simulator start response is unavailable, return 202 with the Pending attempt and its recovery path. Order reads let the user find the same attempt after a lost Checkout response. Reading an attempt returns local state without reconciling it.
- If reconciliation commits payment success and automatic issuance fails, return 200 with payment `Succeeded`, Order `Paid`, cards unissued, and issuance retry available. If local outcome application fails, use the normal error contract and preserve reconciliation of the same attempt.

The approved routes and payload details are in the [HTTP API contract](api.md).

## Testing Decisions

- Assert observable business outcomes, contract responses, and committed state. Use the HTTP API as the highest seam for a complete purchase and for sensitive access and response cases. Use public workflow or module contracts for PostgreSQL guarantees that need controlled failure injection, independent connections, or simulator restart. Use domain unit tests for business rules and a controlled clock.
- Use two projects, UnitTests and IntegrationTests. Unit tests require neither HTTP nor a database. Integration tests use a dedicated real PostgreSQL database with independent initial state. Essential HTTP tests belong in IntegrationTests. Use fresh DbContexts to read committed results and independent connections and contexts for concurrency. The project is at the documentation stage. The approved [testing strategy](testing.md) defines the scenario baseline.

| Coverage | Acceptance criteria |
| --- | --- |
| Domain rules | Catalog accepts both amount boundaries and rejects out-of-range or misaligned amounts. Purchasing accepts 30 cards, rejects 31 and non-positive quantities, combines equal amounts, and preserves fixed order prices. Verify fees, point conversion, the discount cap and its whole-point boundary, earning without remainder carryover, available balance, and one-time reservation transitions. Verify valid and invalid state transitions and card validity before, at, and after expiration, including late confirmation. |
| Atomicity | Prove commit and rollback after partial saves for registration, Checkout (including replacement), successful and failed outcome application, issuance, and Receipt Confirmation. Check the user and account, order and attempt, reservations and cart contents or editability, complete issuance, and confirmation with point award and completion at their respective boundaries. |
| Concurrency and replay | Competing Checkouts and edits preserve the cart restriction and prevent duplicate in-progress orders or attempts. An unresolved attempt blocks replacement. Concurrent reservations cannot exceed available balance. Duplicate outcome application cannot consume or release points or delete another Cart. Concurrent issuance and confirmation produce one collection and one award. Concurrent simulator starts with the same identifier and amount return the same record; a different amount leaves that record intact. |
| Failure recovery and restart | Recover a locally persisted attempt after interrupted simulator start using the same identifier and amount. Preserve the simulator outcome across a failed local commit and across host restart. Reconcile once locally. Retry issuance after committed payment without paying again. Verify notification failure leaves cards accessible and confirmation possible. |
| HTTP behavior | Exercise registration, login, cart management, Checkout, simulator outcome selection, reconciliation, issuance, and Receipt Confirmation in one purchase flow. Check 401 for invalid or expired tokens and 404 for foreign resources, including the simulator endpoint. Verify stable codes for invalid input and state conflicts, pending-attempt recovery, successful payment with issuance retry available, and owner-only disclosure of codes. Verify codes stay out of URLs, notifications, and logs. |

## Out of Scope

- Frontend, guest Checkout, an administrator role or panel, password recovery, email verification, and token refresh.
- Real payment gateway or email delivery to external recipients, third-party card sourcing or resale, card-credit spending, card renewal or reactivation, refunds, and cancellation after successful payment.
- Separate pre-payment order creation, direct public point awards, and a separate item-amount update operation.
- Scheduled processing or reconciliation polling, queues, message brokers, event buses, distributed transactions, sagas, notification retries, and a general-purpose idempotency framework.
- Separate encryption and key management for stored card codes.

## Further Notes

Use the [domain glossary](../GLOSSARY.md) for terminology and the approved [system design](system-design.md), [context map](context-map.md), [module contracts](module-contracts.md), [use cases](use-cases.md), and [project structure](project-structure.md) for design and implementation detail.

For the [assignment](assignment.md), the final report must disclose that payment is simulated, readiness email is captured locally by Mailpit, and the instructor's acceptance of simulated online payment has not been established.
