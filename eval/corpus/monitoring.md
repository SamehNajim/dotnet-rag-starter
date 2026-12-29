# Monitoring and alerts

An alert must be urgent and must need a person. Everything else belongs on a dashboard.

## Service objectives

`orders-api` has an availability objective of 99.9 percent over 30 days. `tracking-api` has 99.5 percent.

## Alert rules

Page on symptoms customers notice, such as failed bookings, and not on causes such as CPU load. Each alert links to a runbook.

## Error budget

When a service has used its whole error budget, feature work stops until the budget is positive again. The product manager and the engineering manager decide on exceptions together.

## Noise

An alert that fired three times without any action is changed or removed.
