# ADR-006 — TargetConvention

Status: ACCEPTED DESIGN.

## Context

Imported visual rest differs from physical frames.

## Alternatives

raw Euler / copied extension / derived local convention.

## Decision and rationale

Child joint, parent connected, local false-world, swap false, derived T. Neutral/inverse identities and real-engine tests.

## Consequences and risks

Initialization must precede frame capture. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

failed/fixed spike and per-joint direction tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
