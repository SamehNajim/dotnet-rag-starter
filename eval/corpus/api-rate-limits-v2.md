# Rate limits: public API v2

Version 2 of the public API is the current version for all customers.

## Limits

Each API key may send 600 requests per minute. Booking requests have a separate limit of 120 per minute.

## Exceeding a limit

The API answers with status 429 and a `Retry-After` header holding the number of seconds to wait.

## Raising a limit

Account managers can raise a version 2 limit to at most 3,000 requests per minute. The Platform team reviews anything above that.
