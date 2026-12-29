# RabbitMQ conventions

All asynchronous messages between services go through one RabbitMQ cluster with three nodes.

## Queues

Use quorum queues. Name a queue after its consumer and the event, for example `tracking.parcel-scanned`.

## Delivery

Messages are delivered at least once, so every consumer must handle duplicates. Store the message ID in the same transaction as the effect, and skip IDs that are already stored.

## Failures

A message that fails five times moves to the dead-letter queue. The owning team empties its dead-letter queue every working day.

## Prefetch

Start with a prefetch count of 20. Lower it when a single message takes more than a second to process.
