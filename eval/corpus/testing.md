# Testing strategy

Tests exist so that we can release on any day without a manual test round.

## Unit tests

Test behaviour through public methods. Do not mock types that you own unless they do I/O.

## Integration tests

Use real PostgreSQL and RabbitMQ in containers. In-memory substitutes behave differently for constraints and transactions, so they are not accepted.

## Load tests

The weekly load test replays the traffic of the busiest hour of last December at double speed.

## Flaky tests

A flaky test is quarantined the same day and must be fixed or deleted within two weeks.
