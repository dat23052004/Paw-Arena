# ADR-003 — SingleAuthority

Status: ACCEPTED DESIGN.

## Context

Several existing components directly write bodies/bones.

## Alternatives

distributed MonoBehaviour writers / coordinator.

## Decision and rationale

One simulation writer and exclusive lifecycle lease. Auditable force and reset ownership.

## Consequences and risks

Coordinator needs bounded buffers not a monolith of game rules. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

writer count and reset tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
