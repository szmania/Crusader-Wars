using System;

namespace CrusaderWars.twbattle
{
    /// <summary>Which side performed the ambush in the current battle.</summary>
    public enum AmbushSide
    {
        None,
        Player,
        Ai
    }

    /// <summary>
    /// CC-171 Phase 7: the surviving ambush contract. The chance-roll machinery
    /// (stance gating, stationary x3 multiplier, mutual exclusion, rate sanity) was
    /// retired when detection moved to reading the CK3 log's advantage modifiers
    /// (DataSearch.IdentifyAmbushSide). Only the side enum and the battle-log
    /// side-identification line remain, since BattleProcessor and the data/battle.log
    /// header still depend on them.
    /// </summary>
    public static class AmbushResolver
    {
        /// <summary>Side identification line for the battle logs, e.g. "[AMBUSH] Player ambushed AI army".</summary>
        public static string DescribeSide(AmbushSide side)
        {
            return side switch
            {
                AmbushSide.Player => "[AMBUSH] Player ambushed AI army",
                AmbushSide.Ai => "[AMBUSH] AI ambushed player army",
                _ => string.Empty
            };
        }
    }
}
