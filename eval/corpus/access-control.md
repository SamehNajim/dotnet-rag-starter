# Access to production

Production access is temporary and tied to a reason.

## Requesting

Run `request-access production --ticket <number>`. Another engineer from the same team approves the request, and access ends after two hours.

## Database reads

Read-only queries go to the reporting replica. Queries on the primary are allowed only during an incident.

## Break-glass

The break-glass account bypasses approval. Using it pages the Security team and needs a written explanation by the end of the next working day.

## Leavers

Accounts are disabled within one hour of a person's last working day ending.
