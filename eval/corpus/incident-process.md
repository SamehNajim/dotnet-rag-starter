# Running an incident

An incident has one commander, who coordinates and does not debug.

## Starting

Type `/incident start` in chat. The bot creates a channel, pages the commander on duty and opens a timeline document.

## Roles

The commander assigns a communications lead, who writes all customer-facing updates, and an operations lead, who is the only person changing production during the incident.

## Closing

The commander closes the incident once the service has been stable for one hour. Temporary fixes are listed in the timeline before the channel is archived.

## Afterwards

A written review is due within five working days. It describes how the system allowed the failure and avoids naming a person as the cause.
