# Backups: tracking database

The tracking database can be rebuilt from depot scan events, so its backups are kept simple.

## Schedule

A full backup runs every Sunday at 03:00 UTC. Write-ahead logs are not archived, so up to a week of data has to be replayed from events.

## Retention

Backups of the tracking database are kept for 14 days. No long-term copy exists.

## Restoring

Restore the latest backup, then run the `replay-scans` job from the backup's timestamp. The whole procedure takes about six hours.

## Testing

A restore is tested once per quarter by the Visibility team.
