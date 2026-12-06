# ADR-005 — JointTechnology

Status: ACCEPTED DESIGN.

## Context

Need explicit axes/limits/drives and grip compliance.

## Alternatives

CharacterJoint / ConfigurableJoint / ArticulationBody.

## Decision and rationale

ConfigurableJoint tree. Supports force-limited angular drives and separate anchors.

## Consequences and risks

Frame and solver tuning are not automatic. This is a target architecture decision, not permission to overwrite legacy production assets.

## Validation

15-case spike then real chain tests. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.
