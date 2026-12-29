# Feature flags

Flags separate releasing code from turning a feature on.

## Naming

A flag name has the owning team, the feature and the word `enabled`, for example `booking.bulk-import.enabled`.

## Lifetime

Remove a release flag within 30 days of reaching full rollout. The build prints a warning for older flags and fails after 60 days.

## Defaults

A flag must default to off, and the service must start when the flag service cannot be reached.

## Kill switches

Permanent flags that turn off an expensive feature under load are called kill switches. They are exempt from the removal rule and are tested every quarter.
