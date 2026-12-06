# ADR-001 — PhysicsFirst

Status: ACCEPTED DESIGN.

## Context

New game requires actual physical reactions.

## Alternatives

capsule puppet / fully animated / physical with assistance.

## Decision and rationale

Physical bodies authoritative; bounded assistance. Eliminates separate collision and visual worlds.

## Consequences and risks

More balance tuning; must allow falling. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

Passive/impulse/motor tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
