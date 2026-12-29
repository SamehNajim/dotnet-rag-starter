# Upgrading .NET

Services run on the current long-term support release of .NET.

## Schedule

Each team moves its services to a new long-term support release within six months of its publication. Short-term releases are used only for internal tools.

## Order

Upgrade `label-printer` first, because it has the least traffic. `orders-api` goes last.

## Checks

Compare memory use and response times for one week after the upgrade. The base image, the SDK in `global.json` and the target framework change in the same pull request.

## Help

The Platform team holds an upgrade clinic every Thursday at 13:00 UTC.
