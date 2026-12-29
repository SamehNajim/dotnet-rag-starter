# Handling secrets

Secrets live in the vault. They are never stored in source control, chat messages or tickets.

## Access

Services read secrets with their own identity at startup. People get temporary access for four hours through the `request-access` command, and every read is logged.

## Rotation

Database passwords rotate every 30 days without manual work. Third-party API keys are rotated by the owning team every 180 days.

## After a leak

Revoke the secret first and investigate second. Then tell the Security team in the `#security-help` channel, even if the secret was exposed for only a few seconds.
