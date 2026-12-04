---
type: "feature"
ticket: 7
title: "Restart-Recovery Reliability Gate"
status: "done"
v6_key: "26-7-restart-recovery-reliability-gate"
sources: []
---

# Restart-Recovery Reliability Gate

No separate v6 build record was found. This status comes from the archived tracker or explicitly recorded planning status.

## Original planning acceptance criteria

**Given** a persistence test expects workflow completion,
**When** the workflow reaches an unexpected terminal state,
**Then** the waiter fails immediately with safe status, topology-log, scripted-request, and counter-state diagnostics.

**Given** a deterministic counter transition is delayed or redelivered after later transitions,
**When** the case counter actor applies it,
**Then** the transition is idempotent across restart and persisted-state evolution remains backward compatible.

**Given** URL ingestion is in flight,
**When** the Aspire topology restarts,
**Then** the workflow reaches `Completed`,
**And** the pending counter survives restart,
**And** every counter bucket drains to zero at completion.

**Given** the correction is verified,
**Then** focused repetition and the full slow integration lane pass,
**And** evidence is not obtained by raising the timeout, suppressing terminal `Failed`, removing the restart, or weakening zero-loss assertions.
