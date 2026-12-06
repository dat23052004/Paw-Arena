# ADR-014 — ConfigurationSoT

Status: ACCEPTED DESIGN.

## Context

Tuning duplicated across scripts/prefabs will drift.

## Alternatives

inspector defaults / mutable globals / versioned immutable profiles.

## Decision and rationale

Profiles generate hash-validated candidate artifacts. Reproducible configuration and per-instance runtime state.

## Consequences and risks

Requires schema migration and stale-artifact rejection. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

hash/idempotency/units validation. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
