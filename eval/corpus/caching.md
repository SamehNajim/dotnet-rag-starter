# Caching guidelines

Redis is used as a cache only. A service must still work, more slowly, when Redis is empty or unavailable.

## Expiry

Every key has a time to live. The default is 10 minutes, with up to 60 seconds of random jitter so that keys do not expire together.

## Invalidation

Delete the key after the database transaction commits. Updating the cached value in place is not allowed, because two writers can finish in the wrong order.

## Stampedes

Expensive values are protected by a short lock, so that one caller recomputes the value while the others wait or use the stale copy.

## Personal data

Names, addresses and phone numbers are never cached.
