# Backups: orders database

The orders database holds every booking and is the most important data in the company.

## Schedule

A full backup runs every night at 01:00 UTC. Write-ahead logs are archived every minute, so at most one minute of data can be lost.

## Retention

Backups of the orders database are kept for 35 days. A monthly copy is kept for seven years for the tax authorities.

## Restoring

Restore to a new instance, never over the running one. A full restore takes about 90 minutes.

## Testing

The Data Platform team restores a backup on the first Monday of each month and compares row counts.
