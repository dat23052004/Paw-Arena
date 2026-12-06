# ADR-007 — MotorAssistance

Status: PROVISIONAL.

## Context

Game needs response without removing impacts.

## Alternatives

full physical / proxy capsule / bounded force assistance.

## Decision and rationale

Bounded COM/pelvis force and upright/turn torque. Practical staged locomotion with physical interactions.

## Consequences and risks

Excess gains can disguise nonphysical behavior. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

impact-yield and no-hover tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
