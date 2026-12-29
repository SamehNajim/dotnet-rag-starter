# Runbook: payments worker, US region

The US `payments-worker` captures card payments through the provider Stonebridge.

## Alert: capture backlog

The alert fires when more than 200 captures wait for longer than 5 minutes. Check for expired provider credentials first, because they rotate every 90 days.

## Restarting

Scale the `payments-worker-us` deployment to zero, wait 120 seconds so that in-flight captures finish, then scale back to six replicas.

## Provider outage

Page the Billing team. The US provider does not allow deferred capture, so new bookings must be paused with the `bookings.us_enabled` setting.

## Refunds

US refunds are sent immediately. A refund above 500 dollars needs approval from the Billing team lead.
