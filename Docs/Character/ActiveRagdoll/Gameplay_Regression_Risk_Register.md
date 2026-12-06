# Gameplay regression risk register

All listed risks are open until the stated gate. Confirmed source constraints are not automatically runtime bugs.

| ID | Risk | Severity / gate | Evidence | Mitigation |
|---|---|---|---|---|
| R01 | Short shin/ankle constraint crowding | high / Phase02 | 0.113475 m shin; collider fit not proven | fit primitives/neutral-folded tests; fallback13 only by versioned decision |
| R02 | Shoulder/clavicle deformation under actual physics | high / Phase04 | source offset + prior conditional acceptance | exact world mapping and golden parity; visual sign-off |
| R03 | Rest-frame joint sign or initialization mismatch | high / Phase03 | failed first spike; corrected initialization | freeze convention; rerun 15 cases + limits/contact/gravity tests |
| R04 | Legacy duplicate authority at migration | critical / Phase13 | motor/puppet/combat bone and velocity writes | factory exclusion, writer assertions, feature rollback |
| R05 | Incorrect 72-driver evaluation | high / Phase04 | not implemented, source drivers require basis/FCurve | source-equivalent evaluator and dense parity before Run |
| R06 | Two-hand grip loop instability | high / Phase10 | no production prototype | compliance/shared budgets/break tests; no infinite constraint |
| R07 | Cosmetic old bindpose/mesh identity mismatch | high / Phase14 | CompatibleMesh equality and bone-name rebinding | versioned R06 catalog; keep old inventory IDs and old assets |
| R08 | Gameplay root-position assumptions | high / Phase13 | LocalMatchActor.Transform and map motor access | actor pose/lifecycle adapters and all map scenarios |
| R09 | Network interaction islands and latency | high / Phase15 | transport not observed | single authority island; server hit/grip validation; snapshot tests |
| R10 | CPU/shape memory cost at 8 actors | medium / Phase12 | prior Editor mesh loaded memory only | standalone build profiler; separate shared/per-instance costs |
| R11 | Merged torso loses desired bend | medium / Phase04/12 | 15-body design tradeoff | human review; compare Full16 without changing visual skeleton |
| R12 | Unapproved gameplay combinations | medium / Phase09/11 | proposed independent-arm policy | playtest holding/punch/stun/jump policy; does not block passive construction |
