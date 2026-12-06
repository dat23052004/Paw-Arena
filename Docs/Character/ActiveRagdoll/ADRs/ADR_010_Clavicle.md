# ADR-010 — Clavicle

Status: PROVISIONAL.

## Context

22-bone skin includes nonphysical clavicles.

## Alternatives

rest / procedural compensation / physical helper.

## Decision and rationale

Rest initially, exact upper-arm world mapping. No extra tiny physical constraint.

## Consequences and risks

Possible shoulder seams require visual gate. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

Phase04 parity + actual shoulder movement. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
