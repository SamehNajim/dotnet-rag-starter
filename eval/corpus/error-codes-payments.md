# Payment error codes

Codes appear in logs and in the `code` field of failed events.

## PAY-1041

The card issuer declined the payment. Do not retry. The customer has to use another card.

## PAY-1042

The provider timed out. The worker retries up to five times with exponential backoff, using the same idempotency key.

## PAY-1043

The idempotency key was reused with a different amount. This is a bug in the caller, so open a ticket for the Booking team.

## PAY-1044

The capture window has expired. The original authorisation is void and the customer must be charged again with a new one.

## PAY-1050

The currency is not enabled for the merchant account. Ask the Billing team to enable it.
