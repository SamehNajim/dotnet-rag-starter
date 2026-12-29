# Service overview

Fernhill Logistics routes parcels between depots. Five services do most of the work, and each has one owning team.

## Services

- `orders-api` accepts bookings and is owned by the Booking team.
- `routing-engine` assigns a depot sequence to each parcel and is owned by the Network team.
- `payments-worker` captures and refunds card payments and is owned by the Billing team.
- `tracking-api` serves parcel status to customers and is owned by the Visibility team.
- `label-printer` renders shipping labels as PDF and is owned by the Booking team.

## Communication

Services exchange events through RabbitMQ. Synchronous calls between services are allowed only from an API to `routing-engine`, because a booking cannot be confirmed without a route.

## Data ownership

A service never reads another service's tables. If data is needed elsewhere, the owner publishes an event and the consumer keeps its own copy.
