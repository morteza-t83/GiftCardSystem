# Main Use Cases

Status: Finalized and approved. Implementation has not started.

References: [system design](system-design.md), [context map](context-map.md), [module contracts](module-contracts.md), [API](api.md), and [testing](testing.md).

## Main purchase workflow

| Use case | Approved behavior |
| --- | --- |
| Register | Atomically create the user and zero-balance loyalty account; failure in either part rolls back both |
| Browse catalog | Public; show preset amounts and allow a custom amount under the approved range and increment rules |
| Create/manage carts | An authenticated user may have multiple independent carts; each controls amounts and quantities, with at most 30 cards in total |
| Quote cart | Check ownership, the discount cap, and the buyer's available points, then return the price without creating an Order or Point Reservation |
| Prepare order within Checkout | Create/reuse an order with fixed items, fee, chosen points, monetary discount, and final amount from the protected cart; order, attempt, and required reservation are one local transaction, not two API requests |
| Replace unpaid order | After definitive failure, changed purchase contents or discount require cancelling the previous unpaid order and creating a replacement; unresolved payment blocks replacement |
| Start payment | Verify order eligibility, atomically record the local attempt and required reservation, and prohibit editing that cart until a definitive local outcome is recorded; call the simulator after commit |
| Start/recover simulator payment | Use PaymentAttemptId and its persisted amount for durable repeatable start; reject the same identifier with a different amount |
| Reconcile outcome | Query the same attempt outside the transaction; atomically apply the local result under concurrency/replay controls; simulator state survives local failure |
| Issue after success | After successful payment commit, immediately try issuance in a separate transaction; collection, every card, and order state are recorded together |
| Retry issuance | Explicit API for a Paid order whose issuance did not finish; repeated issuance returns the existing collection and creates no fresh cards |
| View order/cards | Only the order owner; codes stay out of URLs, email, and logs; cards are active until one year after issue, then expire |
| Confirm receipt | After all cards are issued, the owner explicitly confirms the whole collection; confirmation, purchase points, and order completion commit atomically; repetition is ineffective |
| Notify readiness | If the user has configured email, send a readiness email with an Order link to local Mailpit in Development. Run outside the transaction. Access and confirmation remain available if delivery fails, and delivery is attempted once |

## Error and recovery boundaries

- Definitive payment failure releases the reservation and permits cart editing. It does not remove cart items.
- Successfully recorded payment consumes the reservation and deletes the originating Cart and its items while retaining Order and Payment Attempt history. Later issuance failure does not roll back those changes.
- Unknown outcome or failed local application does not create another attempt; recover the same one.
- Failed issuance leaves no partial collection or cards. The Paid order remains retryable.
- Failed confirmation leaves no partially recorded confirmation, points, or completion. Repeating successful confirmation does not award points again.
- Refunds and cancellation after successful payment, guest checkout, card-credit spending, an administrator panel, and periodic background processing are out of scope.

## Related execution contracts

Registration, login, and module operations are defined in the [module contracts](module-contracts.md). HTTP inputs and responses are in the [API](api.md), code placement is in the [project structure](project-structure.md), and verification requirements are in [testing](testing.md). Operation names describe meaning; exact method signatures are implementation details.
