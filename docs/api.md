# HTTP API Contracts

Status: Finalized and approved.

References: [system design](system-design.md), [use cases](use-cases.md), and [module contracts](module-contracts.md).

## Authentication and ownership

- Catalog is public. Carts, purchases, payment attempts, cards, and loyalty data require authentication.
- Login uses username and password through core Identity services. Email is optional and used for notifications.
- A bearer token is valid for one hour. The user logs in again after expiration; there is no token-refresh flow.
- Resolve actor identity from a validated token. A client-provided UserId does not authorize acting as another user.
- Check ownership separately. Only the order owner can view card codes; codes do not appear in URLs, email, or logs.

## Errors

| HTTP status | Meaning |
| --- | --- |
| 400 | Invalid input, including an out-of-range amount, invalid quantity, discount above the cap, or insufficient available points for a quote |
| 401 | Missing/invalid token, expired token, or incorrect username/password |
| 404 | Resource does not exist or is not owned by the user |
| 409 | Conflict with current state, including editing a cart during payment, insufficient available points at Checkout, or an invalid transition |
| 500 | Unexpected error without exposing internal details |

- Every error has a stable code, such as InsufficientPoints, and a readable message. Tests depend on codes rather than message wording.
- Do not expose internal details or card codes in errors.
- Rollback affects the failed transaction, not earlier commits or the simulator's independent outcome.
- Report actual state. Issuance failure does not turn a successful payment into a failed payment; indicate issuance retry availability.

## Routes

Actor UserId is not an input to user operations; it comes from authentication.

| Method and route | Main input | Result |
| --- | --- | --- |
| POST /api/auth/register | Username, password, optional email | Atomically create user and zero-balance loyalty account |
| POST /api/auth/login | Username and password | Bearer token and lifetime |
| GET /api/me | None | The user's own account information |
| PUT /api/me/email | Optional email | Set or remove notification email |
| GET /api/catalog | None | Preset amounts, minimum, maximum, increment; public |
| POST /api/carts | None | Create a user-owned cart |
| GET /api/carts | None | The user's carts |
| GET /api/carts/{cartId} | Cart identifier | Items, quantities, whether editing is permitted |
| POST /api/carts/{cartId}/quote | `points` (nonnegative 32-bit integer) | `cardTotal`, `fee`, `discount`, and `payableAmount` in whole toman |
| POST /api/carts/{cartId}/items | Card amount and quantity | Add quantity; equal amounts combine in the existing item |
| PUT /api/carts/{cartId}/items/{itemId} | New quantity | Set item quantity to a higher or lower positive value within the Cart limit |
| DELETE /api/carts/{cartId}/items/{itemId} | Item identifier | Remove item |
| POST /api/carts/{cartId}/checkout | Points to spend | Order identifier/details, payment attempt identifier/state, final amount |
| GET /api/orders | None | The user's orders, including information needed to find an in-progress attempt |
| GET /api/orders/{orderId} | Order identifier | Fixed items/amounts, order state, payment information, issued cards for the owner |
| GET /api/payment-attempts/{attemptId} | Attempt identifier | That attempt's local state and amount; no mutation or implicit reconciliation |
| POST /api/payment-attempts/{attemptId}/reconcile | Attempt identifier | Recover start if necessary; query/apply outcome; immediately try issuance after successful local payment recording |
| POST /api/simulation/payment-attempts/{attemptId}/result | `{"outcome":"Succeeded"}` or `{"outcome":"Failed"}` | 200 with `paymentAttemptId` and the selected `paymentStatus`. Only the simulator outcome is recorded. |
| POST /api/orders/{orderId}/issuance | Order identifier | Retry issuance; return the existing collection if already issued |
| POST /api/orders/{orderId}/receipt-confirmation | Order identifier | Confirm receipt, award points once, and complete order |
| GET /api/me/loyalty | None | Balance, reserved points, available points |

- All user resources, including the simulator endpoint, require authentication and ownership checks. Only catalog, registration, and login are public.
- A quote checks the buyer's current available points without reserving them. Checkout rechecks state and available points under the approved locks.
- Item additions and quantity updates require a positive whole quantity. For requests with a nonpositive quantity, read-only validation preserves error precedence for cart ownership, Catalog acceptance, and the cart or item state before any mutation.
- Quote and Checkout return 400 with `DiscountCapExceeded` when the selected discount exceeds 50% of the card total plus fees.
- After checking cart ownership and the discount cap, a quote returns 400 with `InsufficientPoints` when the requested point count exceeds the balance minus reserved points. Checkout returns 409 with the same code when the available points cannot cover the requested reservation.
- Change an item's amount by removing it and adding the new amount. No separate amount-edit operation or pre-payment order-creation API is required.
- A terminal simulator outcome is not reset. Repeating the same outcome is ineffective; requesting the opposite terminal outcome is a conflict.
- Selecting Pending returns 400 with `InvalidPaymentOutcome`. Selecting the opposite terminal outcome returns 409 with `PaymentOutcomeConflict`. A missing or foreign-owned attempt returns 404 with `PaymentAttemptNotFound` on both payment endpoints.
- The payment recording response includes `paymentAttemptId`, `orderId`, `amount`, `paymentStatus`, and `orderStatus`.
- Card codes are returned only in authorized order-detail and issuance outputs. They are never part of a route or link.

## Example interaction

1. Register and log in; obtain a token.
2. Create a cart, add items, and quote the price with the chosen point count.
3. Checkout; obtain OrderId and PaymentAttemptId. The simulator starts using this attempt identifier.
4. Choose an outcome through the simulator API. This changes only its independent state.
5. Reconcile the same attempt; record the local outcome, consume/release points, and update order/cart. On success, immediately try issuance in a separate transaction.
6. Retry reconcile after a local recording failure. Retry issuance after an issuance failure following committed payment.
7. View cards and confirm receipt of the order; award purchase points once.

## Response boundaries in multi-stage failures

- A failed local Checkout transaction leaves none of its new order, attempt, or reservation changes committed.
- Failure to receive the simulator's start response after local commit does not mark the attempt Failed. The attempt remains Pending, and its identifier is available for recovery.
- Local application failure after a definitive simulator outcome does not roll back that outcome. Reconcile the same attempt again.
- Issuance failure after payment commit leaves the order Paid and retryable. It does not create a stored Pending GiftCardIssuance.

## Success responses and representation

- Creating a user, cart, or new Checkout attempt returns 201. Login, reads, quotes, reconcile, issuance, and receipt confirmation return 200. Email updates, quantity updates, and item deletion may return 204 without a body.
- After successful payment reconciliation, the originating Cart returns `404 CartNotFound` and is omitted from the Cart list. Order and Payment Attempt endpoints retain purchase history, and reconciliation can be replayed using the original Payment Attempt ID.
- Adding an item returns 200 with the item and combined quantity, providing one contract for creating a new item and increasing an existing one.
- If local Checkout commits but the simulator-start response cannot be obtained, return 202 with the Pending attempt details and recovery path for that same attempt. Do not claim rollback or definitive payment failure.
- JSON monetary amounts are integers in whole toman and use currency-independent field names such as `payableAmount`. Quantities and points are integers. Timestamps are ISO 8601 UTC; identifiers are strings. Order and payment states are represented by their enum names as JSON strings, such as "AwaitingPayment" and "Pending".
- Read outputs are contract information models, not serialized EF entities or all internal account/user properties.

Example normal Checkout response:

```json
{
  "orderId": "...",
  "paymentAttemptId": "...",
  "orderStatus": "AwaitingPayment",
  "paymentStatus": "Pending",
  "payableAmount": 525000,
  "recoveryPath": "/api/payment-attempts/{attemptId}/reconcile"
}
```

Example reconcile response after successful local recording and issuance:

```json
{
  "orderId": "...",
  "paymentAttemptId": "...",
  "paymentStatus": "Succeeded",
  "amount": 525000,
  "orderStatus": "AwaitingReceiptConfirmation",
  "cardsIssued": true,
  "canRetryIssuance": false
}
```

- If only automatic issuance fails, reconcile still returns the recorded payment outcome with 200 and paymentStatus Succeeded. orderStatus is Paid, cardsIssued is false, and canRetryIssuance is true. An issuance-stage code such as IssuanceNotCompleted can be reported.
- If the local outcome transaction fails, use the approved error policy; reconciliation of the same attempt remains available. Simulator success is not a local commit.
A successful receipt confirmation returns the Order identifier, completed state, UTC confirmation timestamp, and the number of points awarded.

```json
{
  "orderId": "...",
  "orderStatus": "Completed",
  "confirmedAt": "2026-12-13T10:00:00Z",
  "awardedPoints": 105
}
```

- Confirmation before issuance returns 409 with `OrderNotIssued`. A missing or foreign Order returns 404 with `OrderNotFound`.
- After confirmation, the Order detail includes `issuance.receiptConfirmation` with `confirmedAt` and `awardedPoints`.
- Repeating receipt confirmation returns the recorded receipt result without another award. Repeating issuance returns the same collection without moving order state backward.

Error format:

```json
{
  "code": "InsufficientPoints",
  "message": "Not enough available points."
}
```

After a lost Checkout response, the user's order list and details expose the existing attempt. Recovery does not require a general request key or another payment.
