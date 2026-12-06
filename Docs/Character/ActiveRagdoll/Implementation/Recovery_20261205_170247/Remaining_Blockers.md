# Remaining blockers

1. **P02 angular and incremental acceptance:** retained candidate reaches 27.520deg logical violation and 13.630deg locked-axis swing. Whole-rig positional 18/18 is insufficient; 13 pair/chain positional scenarios also fail. Isolate the persistent hip and wrist angular responses and verify native/local cone conventions before further structural tuning.
2. **Integration:** HeavyExtremities remains an independent diagnostic prefab. Its mass redistribution changes COM, drive demands and grip dynamics. Integrate only into the existing CharacterSimulation after the foundation gate passes; never create another gameplay authority.
3. **P03–P10 remain gated:** whole-chain tracking, dense correctives, load-bearing steps, Run speed, jump/landing and actual two-character grab/lift are not newly accepted. Preserve previous candidate implementations.
4. **Scope decisions:** retain the new15-body reference as the next baseline (recommended). ShortLeg13 still requires ankle mapping and stepping validation and has no approval to replace Balanced15. Reduced11 loses necessary articulation. No major topology amendment is adopted.

The next technical decision is angular-joint configuration, not increasing locomotion force. No need to alter source mesh, bone lengths, skinning or corrective deltas.
