# Rate limits: public API v1

Version 1 of the public API is closed to new customers and will be switched off on 30 June 2027.

## Limits

Each API key may send 60 requests per minute. Booking requests have a separate limit of 10 per minute.

## Exceeding a limit

The API answers with status 429 and no `Retry-After` header. Clients should wait a full minute before trying again.

## Raising a limit

Version 1 limits are fixed and cannot be raised. Customers who need more have to move to version 2.
