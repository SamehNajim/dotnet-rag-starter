# Logging

Logs are structured JSON and go to standard output. The platform collects them from there.

## Levels

Use `Error` only when someone should look at it. An expected failure, such as a declined card, is `Information`.

## Correlation

Every log line carries the `trace_id` of the request. Pass the W3C `traceparent` header on outgoing calls and messages.

## Forbidden content

Never log card numbers, passwords, access tokens or full addresses. Log the parcel ID, not the name of the recipient.

## Retention

Logs are searchable for 30 days and then deleted. Audit logs are kept separately for two years.
