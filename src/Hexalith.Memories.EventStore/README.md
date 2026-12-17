# Hexalith.Memories.EventStore

Zero-code DAPR pub/sub subscription for Hexalith.Memories. Auto-discovers CloudEvents published to a configured topic and funnels event payloads through the existing `IngestionWorkflow` without developer-written mapping code.

See `docs/dev/eventstore-integration.md` in the Hexalith.Memories repository for setup, CloudEvents envelope requirements, tenant/case routing configuration, and end-to-end examples.

## CloudEvent command key composition

The internal `CloudEventKeyBuilder` checks the issued tenant and case, canonical source and visible ASCII ID. Its `cev1` key joins that tag and the four components with lowercase `u`. Tenant and case keep their issued forms. Source uses a 52-digit lowercase Crockford SHA-256 digest. ID uses four lowercase hexadecimal length digits followed by reversible Crockford. The maximum rendering is 520 bytes within EventStore's 4,096-byte command idempotency budget. A changed schema, encoding or destination requires a new versioned tag and checked vectors before use.

This builder only composes keys. Ingress and the current deduplication builders remain unchanged. A key provides no evidence of command acceptance or durable suppression.

### Permanent digest reservations

In the configured EventStore Dapr state component, reserve `cdrv1u<tenant>u<digest>` across all cases and event IDs. The owner is the exact ASCII digest input stored as a string, comprising `source`, one NUL byte and the validated source. Treat it as sensitive tenant data. The namespace is an AD-16 tenant erasure target for 34.20.

All writers must use the same Dapr app ID, component and key scope with strong reads and create-only `FirstWrite` using an empty ETag. Dedicate this namespace to the reservation adapter. A legacy writer without the FirstWrite marker can invalidate exclusivity. Configure permanent storage without TTL, eviction or overwrite. Never delete reservations on cancellation, case deletion or failed submission. A matching strong read with an ETag is required even after a successful save.

### Refusal remedies

Record only the refusal code. Keep keys, input values, stored owners and provider exceptions out of diagnostics.

| Code | Action |
| --- | --- |
| `InvalidTenant`, `InvalidCase` | Obtain the exact platform-issued identifier. Reject legacy spellings. |
| `InvalidSource`, `InvalidId` | Correct the producer or ingress. Supply a canonical ASCII RFC 3986 reference of 1–2048 bytes with lowercase scheme and host, valid percent escapes and an ID of 1–256 visible ASCII bytes. |
| `UnknownFamily`, registration error | Check the allocated tag, position order, byte vectors, outputs and destination. Use a new tag for any change. |
| `DestinationOverflow` | Register a shorter valid family or use a scoped lookup. Never truncate a value. |
| `DigestCollision` | Withhold the later identity, preserve the original owner and escalate for a versioned encoding change. |
| `OwnershipUnconfirmed` | Check component availability, consistency and state integrity. Restore trustworthy ownership evidence and retry the exact input. Never bypass or reset the reservation. |
