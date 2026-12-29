# Runbook: payments worker, EU region

The EU `payments-worker` captures card payments through the provider Klarbank.

## Alert: capture backlog

The alert fires when more than 500 captures wait for longer than 10 minutes. Check the provider status page first, because most backlogs start there.

## Restarting

Scale the `payments-worker-eu` deployment to zero, wait 60 seconds so that in-flight captures finish, then scale back to four replicas.

## Provider outage

Switch the `payments.capture_mode` setting to `deferred`. Bookings continue and captures are kept for up to 72 hours.

## Refunds

EU refunds are sent in a daily batch at 02:00 UTC. A refund above 1,000 euros needs approval from the Billing team lead.
