# Module Contracts

Status: Finalized and approved.

References: [system design](system-design.md), [context map](context-map.md), [domain glossary](../GLOSSARY.md), and [API](api.md). Operation names describe contract semantics; exact method signatures are implementation details.

## Contract principles

- Application-level workflows call public module interfaces. Business rules stay in their owning modules.
- Transfer required information, not mutable aggregates, EF entities, or DbContexts.
- Enforce authentication and resource ownership. The transaction coordinator is only a transaction-management tool.
- Payment-simulator and notification calls occur outside cross-module database transactions.

## Cart Quote

- Purchasing checks cart ownership and applies the discount cap. The workflow then asks Loyalty whether the buyer has enough available points for the requested discount.
- A quote creates no Order or Point Reservation. Checkout rechecks availability when reserving points.

## Checkout

- One API operation accepts the originating cart and user-selected point count. Actor identity comes from a validated token.
- Create or reuse the appropriate order, create the attempt, and reserve required points in one local transaction, following the approved lock order. Call the simulator after commit.
- A new order's prices and items come from the protected cart. There is no separate API for creating an order before starting payment.
- An unchanged purchase after failed payment can reuse its order. Changes to purchase contents or discount require a replacement.
- An unresolved attempt prevents another attempt or replacement order for the same cart. Recover that existing attempt instead.
- Checkout rollback covers all local changes, including new-order creation or replacement when performed.

## Payment infrastructure: repeatable start

| Element | Contract |
| --- | --- |
| Input | PaymentAttemptId and that attempt's persisted amount |
| Output | The simulator payment for that identifier and its current state |
| Repeat with the same amount | Return the same payment and state; do not create or reset a payment |
| Repeat with a different amount | Reject without changing the existing record |
| Concurrency | Atomic insert-or-retrieve under unique PaymentAttemptId |
| Durability | Simulator state table in PostgreSQL, independently committed and recoverable after application restart |

- OrderId is not the repeatable-start key. Distinct attempts for the same order have distinct simulated payments.
- The amount comes from the persisted attempt. Recovery does not choose a new amount.
- Persist the local attempt first, then start the simulator with that identifier.
- After disconnection or incomplete start, repeat the same identifier and amount, then query the outcome.
- The guarantee must use persistent database uniqueness and atomic operations; unprotected check-then-insert or in-memory locking is insufficient.
- No general request/response store or generic idempotency framework is required.

## Payment infrastructure: query and local application

- Query using the same attempt identifier. An unknown outcome does not create another payment and retains the reservation and cart-edit restriction.
- Choosing the simulator outcome and querying/applying it locally are separate API requests. Before an outcome is selected, it remains pending.
- Apply a definitive outcome in a short cross-module transaction, under the approved locks and with state rechecked.
- Local rollback does not change the simulator's independent outcome. Repeating reconciliation recovers that same outcome.
- A previously applied outcome does not repeat point, order, or cart effects. A terminal local outcome cannot change to its opposite.
- Reconciliation is explicitly requested through the API. There is no periodic background poller.
- After successful local payment commit, immediately try issuance in a separate transaction. Failure leaves the order Paid and permits explicit issuance retry.

## Identity and authentication

- Registration creates the Identity user and zero-balance Loyalty account in one shared transaction; failure in either part rolls back both.
- Login uses username and password. Email is optional and used for notifications.
- Login returns a bearer token valid for one hour, sent in the Authorization header. There is no token-refresh flow.
- Resolve actor identity from a validated token, not a client-provided UserId. Resource ownership must be checked independently of token validity.
- Core ASP.NET Core Identity services remain behind the module boundary. Other modules do not receive Identity models.

## Catalog

| Operation | Input | Output and rule |
| --- | --- | --- |
| Read catalog | None | Preset amounts, minimum, maximum, increment |
| Validate amount | Amount in toman | Accept or reject the amount; Catalog owns range and increment rules |

Catalog reads configuration. It has no administration panel, aggregate, or DbContext merely for symmetry.

## Purchasing

| Operation | Required information | Responsibility |
| --- | --- | --- |
| Create/read the user's carts | Valid identity; CartId for reading | Ownership and cart information |
| Change items | Cart, quantity or item, and Catalog's amount validation result for additions | Lock cart; check ownership, no payment in progress, positive quantity, and total limit of 30 |
| Quote price | Cart and monetary discount corresponding to points, supplied by Loyalty | Card totals, fee, discount-cap validation, and final price; no reservation or order creation |
| Prepare Checkout | Protected cart, chosen point count, Loyalty's corresponding discount | Create/reuse order, replace a prior unpaid order when allowed, and return a fixed payable-order snapshot |
| Read owned order | Valid identity and OrderId | Ownership and fixed order details/state |
| Lock order for a workflow | Valid identity and OrderId | Lock through the owning module without exposing an EF entity or mutable aggregate |
| Apply payment success | Order and verified attempt outcome | Update the Order and delete the originating Cart and its items on the first successful application |
| Record successful issuance | Order and issuance result | Move the order to awaiting receipt confirmation |
| Complete order | Order with new receipt confirmation and point-award result | Complete within the receipt-confirmation transaction |

- Purchasing owns the fee formula, discount cap, and final payable price. The coordinator does not calculate them.
- Persisted order items and amounts are fixed. Changes to an unpaid purchase use replacement.
- The cart cannot change during payment. Successful application deletes the originating Cart and its items. Reconciliation can replay after that Cart is gone and leaves other Carts untouched.
- Retain Orders, their original Cart IDs, and Payment Attempts for tracking. A later purchase uses a new Cart.

## Payments

| Operation | Input | Output and rule |
| --- | --- | --- |
| Read attempt | PaymentAttemptId | OrderId, fixed amount, local state; verify order ownership before returning a public response |
| Create local attempt | Payable-order information approved by Purchasing | A new attempt in that OrderPayment; prohibit a new attempt while unresolved or after success |
| Check/apply local outcome | Verified simulator outcome for the same identifier and amount | Transition from Pending to a terminal outcome, or report the previously recorded outcome without repeating effects |

- OrderPayment is one root per order, containing attempts with independent identifiers.
- The durable simulator contract is the outcome source. A client cannot mark payment successful by sending a flag to reconcile.
- Outcome identifier and amount must correspond to the persisted attempt. An unrelated response cannot be applied.
- The application workflow invokes the owners' contracts for order and loyalty effects in the same transaction. Payments does not directly modify their tables.
- Keep a small attempt record: related order, payment/attempt identifier, amount, and state. Additional sensitive gateway data is not required.

## Loyalty

| Operation | Input | Output and rule |
| --- | --- | --- |
| Create account | Registered user's identifier | Zero-balance account within the registration transaction |
| Read account | Valid user identity | Balance, reserved points, available points |
| Check available points | Valid user identity and nonnegative point count | Whether the requested count is at most the available points, without reserving any |
| Convert points to discount | Nonnegative integer point count | Corresponding amount at 100 toman per point; no reservation |
| Reserve | User, PaymentAttemptId, point count | Lock account, verify sufficient availability, create the reservation for that attempt |
| Consume/release | That attempt's reservation and definitive outcome | One terminal transition; repeating it does not change balance again |
| Award confirmed purchase points | User and the confirmed order's actual paid amount | Calculate floor of paid amount divided by 5,000; add points under the account lock |

- The 50% discount cap and final order price are not Loyalty rules.
- Available points equal balance minus active reservations. Consumption decreases balance and reserved points. Release decreases reserved points, restores availability, and retains the reservation's terminal state for replay.
- Award points during new receipt confirmation. A repeated confirmation returns the existing result before another award call. Confirmation, award, and order completion are one transaction.
- Point count and paid amount come from valid owning-module information. No public API directly adds points.

## GiftCards

| Operation | Input | Output and rule |
| --- | --- | --- |
| Read collection | OrderId whose ownership Purchasing has verified | Collection and cards for the owner |
| Issue | Authorized paid order and its fixed items, under the order lock | The complete new or existing collection, with an indicator of whether it was created by this call |
| Confirm receipt | User-owned order, under its lock | New confirmation or the previous result; indicate whether confirmation is new so the workflow can continue |
| Determine validity | Stored issue/expiration times and controllable current time | Active before the boundary, Expired at or after it |

- Repeated issuance returns the existing collection and does not move the order back to awaiting confirmation. A completed order remains completed.
- When no collection exists, first issuance requires a paid order. Do not create a Pending issuance record.
- Each UUIDv4 code is unique and owner-visible. Confirmation does not change issuance or codes.
- Confirmation covers the whole collection, not individual cards. Expiration does not prevent late confirmation.
- GiftCards does not award points or complete the order itself. The application workflow connects a new-confirmation result to Loyalty and Purchasing calls.

## Readiness email

- Input is the user's configured email and order-readiness notification data with the order link. Do not include a card code.
- Execute after issuance is recorded and outside the database transaction. The replaceable notifier uses SMTP to send to Mailpit in Development. Mailpit captures messages locally. Delivery has no queue or retry.
- Failure does not undo issuance or receipt confirmation. Order APIs still expose cards and confirmation to the owner.

## Transaction and lock boundaries

- Lock order is Cart, Order, OrderPayment, then LoyaltyAccount; each workflow takes only the locks it needs.
- Lock, recheck, and modify through the owning module. Do not transfer EF entities or table access across boundaries.
- Participating independent DbContexts share one DbConnection and DbTransaction and enlist through UseTransaction. Modules may save inside it; the coordinator commits once.
- Workflows branch on contract results; they do not take over business formulas or validation.
- Simulator state is independently committed. External calls and notifications do not run while these database locks are held.
- The coordinator stays limited to transaction start, commit, and rollback. It is not a general workflow framework, saga, broker, or distributed transaction facility.
