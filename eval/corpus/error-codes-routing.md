# Routing error codes

Codes returned by `routing-engine` in the `code` field of a failed response.

## RTE-2041

No depot covers the destination postcode. The booking is rejected and the customer sees a coverage message.

## RTE-2042

The route calculation exceeded its limit of 800 milliseconds. The caller may retry once.

## RTE-2043

The parcel is heavier than every vehicle on the route allows. The limit is 70 kilograms on standard routes.

## RTE-2044

The network map is older than 24 hours. Reload it with the `reload-map` job before accepting further bookings.
