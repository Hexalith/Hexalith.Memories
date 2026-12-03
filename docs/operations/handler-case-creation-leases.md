# Handler case-creation leases

The Dapr-backed case mapping store uses a tenant- and aggregate-scoped lease to coordinate
automatic case creation. Once a durable case mapping exists, event routing uses the mapping
without waiting for the lease.

The built-in store lets each lease expire after its existing 30-second TTL. It does not delete
the lock at the end of an attempt, because a holder that finishes late must not release a
replacement holder's lock. A failed attempt that has not written a mapping can leave that lease
active until it expires. The same wait can occur if a freshly published mapping is deleted
while its lease is still active. Competing deliveries wait up to five seconds for either the
mapping or the lease. If neither becomes available, the existing `ScheduleFailed` response
returns HTTP 500 and Dapr retries the delivery. Do not remove the lock to force an early retry.

The lock key did not change. During a mixed-version rollout, old handlers can still delete a
replacement holder's lease on late release. Drain all old handlers, including their in-flight
case-creation attempts, before relying on late-release protection. Rolling back to the old
code restores the unconditional release behavior.
