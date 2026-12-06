# ADR-008 — ParallelStates

Status: ACCEPTED DESIGN.

## Context

One exclusive combat phase prevents independent hands.

## Alternatives

single FSM / stacked clip layers / parallel state regions.

## Decision and rationale

Global + locomotion + independent arms + separate grips. Composes Run/Jump with hand actions deterministically.

## Consequences and risks

Policy for incompatible actions must be explicit. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

compatibility matrix + one-shot tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
