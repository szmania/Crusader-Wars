using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 11: the corrected chance table. Player: stance OFF -> 0%,
    /// stance ON base 5%, smaller army 15% (replaces base), stationary x3,
    /// both 45%, clamp 1.0, zero stays zero. AI mirrors it. The stationary
    /// multiplier belongs to the AMBUSHER (the stationary side) - not the victim.
    /// </summary>
    public class AmbushChanceTests
    {
        // ---------------- Player chance ----------------

        [Fact]
        public void PlayerChance_Base_IsFivePercent()
        {
            double chance = AmbushResolver.GetEffectivePlayerChance(
                AmbushResolver.DefaultPlayerChance, playerSmaller: false, playerStationary: false);
            Assert.Equal(0.05, chance, 10);
        }

        [Fact]
        public void PlayerChance_SmallerArmy_IsFifteenPercent()
        {
            double chance = AmbushResolver.GetEffectivePlayerChance(
                AmbushResolver.DefaultPlayerChance, playerSmaller: true, playerStationary: false);
            Assert.Equal(0.15, chance, 10);
        }

        [Fact]
        public void PlayerChance_Stationary_TriplesBase()
        {
            double chance = AmbushResolver.GetEffectivePlayerChance(
                AmbushResolver.DefaultPlayerChance, playerSmaller: false, playerStationary: true);
            Assert.Equal(0.15, chance, 10);
        }

        [Fact]
        public void PlayerChance_SmallerAndStationary_StacksTo45Percent()
        {
            double chance = AmbushResolver.GetEffectivePlayerChance(
                AmbushResolver.DefaultPlayerChance, playerSmaller: true, playerStationary: true);
            Assert.Equal(0.45, chance, 10);
        }

        [Fact]
        public void PlayerChance_ClampsToOne()
        {
            // A high base (from a future config source) times the x3 multiplier must clamp.
            double chance = AmbushResolver.GetEffectivePlayerChance(
                baseChance: 0.5, playerSmaller: false, playerStationary: true);
            Assert.Equal(1.0, chance, 10);
        }

        [Fact]
        public void PlayerChance_ZeroStaysZero_EvenWhenStationary()
        {
            double chance = AmbushResolver.GetEffectivePlayerChance(
                baseChance: 0.0, playerSmaller: false, playerStationary: true);
            Assert.Equal(0.0, chance, 10);
        }

        // ---------------- AI chance ----------------

        [Fact]
        public void AiChance_Base_IsFivePercent()
        {
            double chance = AmbushResolver.GetEffectiveAiChance(
                AmbushResolver.DefaultAiChance, aiSmaller: false, aiStationary: false);
            Assert.Equal(0.05, chance, 10);
        }

        [Fact]
        public void AiChance_SmallerArmy_IsFifteenPercent()
        {
            double chance = AmbushResolver.GetEffectiveAiChance(
                AmbushResolver.DefaultAiChance, aiSmaller: true, aiStationary: false);
            Assert.Equal(0.15, chance, 10);
        }

        [Fact]
        public void AiChance_Stationary_TriplesBase()
        {
            double chance = AmbushResolver.GetEffectiveAiChance(
                AmbushResolver.DefaultAiChance, aiSmaller: false, aiStationary: true);
            Assert.Equal(0.15, chance, 10);
        }

        [Fact]
        public void AiChance_SmallerAndStationary_StacksTo45Percent()
        {
            double chance = AmbushResolver.GetEffectiveAiChance(
                AmbushResolver.DefaultAiChance, aiSmaller: true, aiStationary: true);
            Assert.Equal(0.45, chance, 10);
        }

        [Fact]
        public void AiChance_ClampsToOne()
        {
            double chance = AmbushResolver.GetEffectiveAiChance(
                baseChance: 0.5, aiSmaller: false, aiStationary: true);
            Assert.Equal(1.0, chance, 10);
        }

        // ---------------- Corrected stationary mapping (through Resolve) ----------------

        [Fact]
        public void StanceOff_PlayerChanceIsZero_EvenWhenStationaryAndSmaller()
        {
            // Guaranteed roll for every chance > 0; a zero player chance must skip
            // the player branch entirely, so the only outcome is Ai or None.
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 500,
                stationarySide: "player", playerStance: false,
                random: new StubRandom(0.0));

            Assert.NotEqual(AmbushSide.Player, roll);
        }
    }
}
