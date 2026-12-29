# Data retention and deletion

We keep personal data only for as long as a law or an open claim requires.

## Periods

Recipient names and addresses are deleted 180 days after delivery. Booking totals without personal data are kept for ten years.

## Deletion requests

A customer's deletion request is completed within 30 days. The `erase-customer` job removes the data from all services and writes a confirmation to the audit log.

## Backups

Deleted data can remain in backups until those expire. After a restore, the `erase-customer` job is run again for all requests since the backup date.
