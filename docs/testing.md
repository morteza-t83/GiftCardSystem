# Testing Strategy

Status: Finalized and approved. No tests have been written or executed yet.

References: [system design](system-design.md), [use cases](use-cases.md), [module contracts](module-contracts.md), and [API](api.md).

## Two test projects

- UnitTests covers domain rules without a database or HTTP, with controllable time.
- IntegrationTests uses real PostgreSQL, independent DbContexts, and shared transactions. Essential API tests also belong in this project.
- Keep the test database separate from normal development/demo data. Scenarios use known, independent initial state.
- SQLite and EF InMemory do not replace tests of PostgreSQL transactions, locks, constraints, or rollback.
- Do not create a third API/end-to-end test project or repetitive tests for every simple getter.

## Domain rules

| Subject | Meaningful coverage |
| --- | --- |
| Card amount | Both range endpoints valid; outside range or a non-1,000-toman increment invalid |
| Quantity | Positive integer; total 30 accepted, 31 rejected, equal amounts combine, and quantity can increase or decrease |
| Pricing | 5% fee; point conversion in Loyalty and 50% cap in Purchasing; fixed order prices |
| Earned points | One point per complete 5,000 toman actually paid after discount; no remainder carryover |
| Reservations | Insufficient balance, no over-reservation, consumption/release once, no fractional points |
| States | Valid transitions and rejection of invalid ones; terminal attempt/reservation outcomes |
| Expiration | Controlled time before, exactly at, and after the boundary; late receipt confirmation independent of card validity |

Cap-boundary example: a 10,000-toman card costs 10,500 including fee. The cap is 5,250; with whole points worth 100 toman, 52 points are valid and 53 are invalid. This follows the approved rules and is not another cap or conversion rate.

Quote API coverage verifies that the buyer can request exactly the available point count and that a request within the discount cap returns `InsufficientPoints` when the balance is too low or points are already reserved.

## Atomicity and rollback

For every operation below, verify both successful commit and a failure after some changes have been saved but before final commit. Read results through fresh DbContexts so tracked state cannot be mistaken for committed data.

| Operation | Related data to inspect |
| --- | --- |
| Registration | User and zero-balance loyalty account |
| Checkout | New order or replacement, payment attempt, reservation; a failed replacement must not leave the old order incorrectly cancelled |
| Record successful payment | Attempt outcome, reservation consumption, order state, deletion of the originating Cart and its items with Order and Payment Attempt history retained |
| Record failed payment | Attempt outcome, reservation release, ability to edit cart again |
| Issuance | Collection, every card, order state; no partial collection or cards |
| Receipt confirmation | Confirmation, purchase points, completed order |

## Real concurrency

- Use independent connections and DbContexts, not concurrent calls sharing one context.
- Two Checkouts for one cart must not create duplicate in-progress orders or attempts. Concurrent editing must not modify a cart with payment in progress.
- Replacement must not bypass an order's unresolved payment.
- Two reservations against one account must not exceed its shared balance. Other carts can use only unreserved points.
- Applying an outcome twice settles points once. Replay after Cart deletion preserves any other Cart.
- Two issuance requests create one collection and one set of codes. Two confirmations award points once.
- Two simulator starts using the same PaymentAttemptId and amount return the same record. A different amount is rejected without changing the existing outcome.

## Recovery and restart

- Persist a local attempt, then interrupt the flow before the simulator-start response is received. Recover with the same identifier and amount, without another attempt or payment.
- Verify that Orders and Payment Attempts persist integer enum values while returning the enum names in HTTP responses.
- Persist a definitive simulator outcome, then fail local outcome application. The simulator state survives; reconciliation applies local effects once.
- Restart the application host against the same database. Recover simulator state and repeatable start from durable records rather than the previous service's memory.
- Fail issuance after payment commit. The order remains Paid, and issuance retry creates the cards without another payment.
- Verify the captured SMTP message in Mailpit contains the recipient and Order link and excludes card codes. Use the Mailpit setup in the [README](../README.md).
- Fail notification. Do not roll back cards or confirmed points, and do not block confirmation through the API.

## API

- Exercise one complete registration, login, cart, Checkout, simulator-outcome selection, reconciliation, issuance, and receipt-confirmation flow.
- Invalid/expired tokens return 401; another user's resources return 404. The simulator endpoint must also check ownership.
- Distinguish invalid input and state conflicts through stable error codes.
- Expose card codes only in authorized owner responses, never in URLs, notifications, or logs.
- Concentrate HTTP tests on sensitive behavior and one complete workflow; do not duplicate tests for each simple getter.

## Scope of verification

Tests verify the approved behavior of this project. This strategy does not add product capabilities or infrastructure requirements. Actual test implementation and execution belong to the implementation phase.
