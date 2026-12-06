# ADR-002 — ThreeRepresentations

Status: ACCEPTED DESIGN.

## Context

Target and actual pose must not overwrite one skeleton.

## Alternatives

three GameObject rigs / buffers / shared Animator bones.

## Decision and rationale

Pose buffer + physical sibling tree + unchanged visual22. Explicit ownership without duplicate animated hierarchy.

## Consequences and risks

Requires bind mapping and instrumented ordering. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

Writer/mapping tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
