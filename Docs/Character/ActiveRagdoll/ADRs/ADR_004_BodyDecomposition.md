# ADR-004 — BodyDecomposition

Status: PROVISIONAL.

## Context

Short legs and physical grips need deliberate layout.

## Alternatives

11 / 15 / 16 / fallback13.

## Decision and rationale

15 bodies, merged torso, hands and feet separate. Keeps contact affordances without extra spine joint.

## Consequences and risks

Ankle crowding and reduced torso bend. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

Phase02 fit/drop; Phase04 visual comparison. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
