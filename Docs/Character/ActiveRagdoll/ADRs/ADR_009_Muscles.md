# ADR-009 — Muscles

Status: PROVISIONAL.

## Context

Active limbs should give under load.

## Alternatives

infinite tracking / force PD / acceleration PD.

## Decision and rationale

Finite force-mode drives with bounded ramps. Mass/load visibly matter; gains have units.

## Consequences and risks

Critical damping formula only a heuristic. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

step/impact/load/saturation sweep. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
