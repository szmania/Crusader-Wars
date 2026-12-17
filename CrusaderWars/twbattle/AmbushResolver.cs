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
    /// Pure, unit-testable ambush resolution logic for CC-171.
    ///
    /// Chance rules (Phase 2 defaults; Phase 3 wires the chances to CC options):
    ///  - Player: 5% base, and only when the army-window ambush stance is enabled.
    ///  - AI: 5% base, raised to 15% when the AI army is smaller than the player army.
    ///  - x3 multiplier for the attacker when the defending side was stationary when attacked.
    ///  - Mutual exclusion: at most one side ambushes per battle (the player wins ties).
    /// </summary>
    public static class AmbushResolver
    {
        // Qualitative ambush chance levels
        public const double Chance_Never = 0.0;
        public const double Chance_Unlikely = 0.10;
        public const double Chance_Moderate = 0.25;
        public const double Chance_VeryLikely = 0.45;

        // Default is Moderate for both player and AI
        public const double DefaultPlayerChance = Chance_Moderate;
        public const double DefaultAiChance = Chance_Moderate;

        // Maximum total ambush chance (including stationary multiplier)
        public const double MaxTotalChance = 0.50;

        // Army size ratio thresholds for scaling
        public const double SizeRatio_Significant = 0.5;   // Smaller army < 50% of larger
        public const double SizeRatio_Moderate = 0.75;     // Smaller army < 75% of larger

        // Chance boosts for army size disadvantage
        public const double Boost_Significant = 0.15;      // +15% when significantly smaller
        public const double Boost_Moderate = 0.08;         // +8% when moderately smaller

        public const double StationaryMultiplier = 3.0;
        public const double AiSmallerArmyChance = 0.15;
        public const double StationaryMultiplier = 3.0;

        private static readonly Random _sharedRandom = new Random();

        /// <summary>Result of one ambush resolution attempt.</summary>
        public readonly struct AmbushOutcome
        {
            public AmbushSide Side { get; }

            /// <summary>Effective chance the ambusher's roll used, for logging.</summary>
            public double EffectiveChance { get; }

            /// <summary>True when the stationary x3 multiplier was applied to the ambusher's chance.</summary>
            public bool StationaryApplied { get; }

            public AmbushOutcome(AmbushSide side, double effectiveChance, bool stationaryApplied)
            {
                Side = side;
                EffectiveChance = effectiveChance;
                StationaryApplied = stationaryApplied;
            }

            public bool IsAmbush => Side != AmbushSide.None;
        }

        /// <summary>Player ambush chance after the stationary multiplier (x3 when the AI defender was stationary).</summary>
        /// <summary>Player ambush chance: base chance from qualitative setting, boosted by army size disadvantage,
        /// then multiplied by stationary multiplier. Capped at MaxTotalChance.</summary>
        public static double GetEffectivePlayerChance(int playerSoldiers, int aiSoldiers, bool aiSideStationary, double playerChance = DefaultPlayerChance)
        {
            double chance = playerChance;

            // Army size scaling: smaller army gets a boost
            if (playerSoldiers > 0 && aiSoldiers > 0)
            {
                double ratio = (double)playerSoldiers / aiSoldiers;
                if (ratio < SizeRatio_Significant)
                    chance += Boost_Significant;
                else if (ratio < SizeRatio_Moderate)
                    chance += Boost_Moderate;
            }

            if (aiSideStationary) chance *= StationaryMultiplier;

            return Math.Min(chance, MaxTotalChance);
        }

        /// <summary>AI ambush chance: base chance from qualitative setting, boosted by army size disadvantage,
        /// then multiplied by stationary multiplier. Capped at MaxTotalChance.</summary>
        public static double GetEffectiveAiChance(int playerSoldiers, int aiSoldiers, bool playerSideStationary, double aiChance = DefaultAiChance)
        {
            double chance = (aiSoldiers < playerSoldiers) ? AiSmallerArmyChance : aiChance;
            if (playerSideStationary) chance *= StationaryMultiplier;
            return Math.Min(chance, 1.0);
        }

        /// <summary>
        /// Resolves whether an ambush occurs and which side is the ambusher.
        /// The player can only ambush with the stance enabled; the AI needs no stance.
        /// When both rolls succeed the player takes the ambush so both sides can never
        /// ambush each other in the same battle.
        /// </summary>
        /// <param name="playerSoldiers">Total soldiers on the player's side.</param>
        /// <param name="aiSoldiers">Total soldiers on the AI's side.</param>
        /// <param name="playerHasAmbushStance">Army-window ambush stance toggle state.</param>
        /// <param name="playerSideStationary">Player's side was the stationary defender when attacked.</param>
        /// <param name="aiSideStationary">AI's side was the stationary defender when attacked.</param>
        /// <param name="playerChance">Base player ambush chance (0-1).</param>
        /// <param name="aiChance">Base AI ambush chance (0-1).</param>
        /// <param name="random">Optional RNG for deterministic tests; a shared instance is used when null.</param>
        public static AmbushOutcome Resolve(
            int playerSoldiers,
            int aiSoldiers,
            bool playerHasAmbushStance,
            bool playerSideStationary,
            bool aiSideStationary,
            double playerChance = DefaultPlayerChance,
            double aiChance = DefaultAiChance,
            Random? random = null)
        {
            if (playerSoldiers <= 0 || aiSoldiers <= 0)
            {
                return new AmbushOutcome(AmbushSide.None, 0.0, false);
            }

            Random rng = random ?? _sharedRandom;

            double effectivePlayerChance = playerHasAmbushStance ? GetEffectivePlayerChance(aiSideStationary, playerChance) : 0.0;
            double effectiveAiChance = GetEffectiveAiChance(playerSoldiers, aiSoldiers, playerSideStationary, aiChance);

            // Mutual exclusion: when both rolls succeed the player takes the ambush.
            if (effectivePlayerChance > 0 && rng.NextDouble() < effectivePlayerChance)
            {
                return new AmbushOutcome(AmbushSide.Player, effectivePlayerChance, aiSideStationary);
            }
            if (rng.NextDouble() < effectiveAiChance)
            {
                return new AmbushOutcome(AmbushSide.Ai, effectiveAiChance, playerSideStationary);
            }
            return new AmbushOutcome(AmbushSide.None, 0.0, false);
        }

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
