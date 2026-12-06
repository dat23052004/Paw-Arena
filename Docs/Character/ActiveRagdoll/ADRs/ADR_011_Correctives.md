# ADR-011 — Correctives

Status: ACCEPTED DESIGN.

## Context

72 source drivers are not FBX runtime behavior.

## Alternatives

ignore / approximate Unity Euler / source-equivalent evaluator.

## Decision and rationale

Evaluate actual presented pose through measured bases and FCurves. Preserves authored deformation intent.

## Consequences and risks

Branch/wrap/combined driver correctness. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

early Phase04 dense golden tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
