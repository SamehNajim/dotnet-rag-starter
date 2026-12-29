# Database migrations

Schema changes ship separately from the code that needs them, so that old and new versions can run side by side during a rollout.

## Expand and contract

Add the new column or table first. Deploy code that writes both shapes. Backfill old rows. Remove the old column in a later release, at least seven days after the last reader is gone.

## Locks

Set `lock_timeout` to 3 seconds in every migration. A migration that waits longer for a table lock blocks all queries queued behind it, so failing and retrying is safer.

## Large tables

Create indexes with `CREATE INDEX CONCURRENTLY`. Backfill in batches of 5,000 rows with a pause between batches, and watch replication lag while the job runs.

## Reviews

Any migration that touches a table with more than ten million rows is reviewed by the Data Platform team.
