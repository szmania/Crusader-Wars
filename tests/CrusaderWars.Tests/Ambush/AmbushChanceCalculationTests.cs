using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 2/3: ambush chance calculation.
    ///
    /// Covers the base rates (5% player, 5% AI), the AI-smaller-army bump to 15%, the supplied
    /// chance overrides wired from the CC options, and the clamp to 1.0 so an over-large chance
    /// can never produce an invalid probability.
    /// </summary>
    public class AmbushChanceCalculationTests
    {
        private const int Precision = 6;

        [Fact]
        public void GetEffectivePlayerChance_DefaultsToFivePercent_WhenAiSideNotStationary()
        {
            Assert.Equal(AmbushResolver.DefaultPlayerChance,
                AmbushResolver.GetEffectivePlayerChance(aiSideStationary: false), Precision);
        }

        [Fact]
        public void GetEffectivePlayerChance_UsesSuppliedChance_WhenAiSideNotStationary()
        {
            Assert.Equal(0.20, AmbushResolver.GetEffectivePlayerChance(false, 0.20), Precision);
        }

        [Fact]
        public void GetEffectivePlayerChance_ClampsToOne_WhenChanceTimesMultiplierExceedsOne()
        {
            // 0.5 * 3 = 1.5 -> clamped to 1.0
            Assert.Equal(1.0, AmbushResolver.GetEffectivePlayerChance(true, 0.5), Precision);
        }

        [Fact]
        public void GetEffectivePlayerChance_ZeroChanceStaysZero_EvenWhenStationary()
        {
            Assert.Equal(0.0, AmbushResolver.GetEffectivePlayerChance(true, 0.0), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_DefaultsToFivePercent_WhenAiNotSmallerAndPlayerNotStationary()
        {
            Assert.Equal(AmbushResolver.DefaultAiChance,
                AmbushResolver.GetEffectiveAiChance(1000, 1000, playerSideStationary: false), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_UsesSuppliedChance_WhenAiNotSmaller()
        {
            Assert.Equal(0.10, AmbushResolver.GetEffectiveAiChance(1000, 2000, false, 0.10), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_RaisesToFifteenPercent_WhenAiArmySmaller()
        {
            Assert.Equal(AmbushResolver.AiSmallerArmyChance,
                AmbushResolver.GetEffectiveAiChance(2000, 1000, false), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_EqualArmiesAreNotSmaller_StaysAtBaseChance()
        {
            Assert.Equal(AmbushResolver.DefaultAiChance,
                AmbushResolver.GetEffectiveAiChance(500, 500, false), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_LargerAiArmyStaysAtBaseChance()
        {
            Assert.Equal(AmbushResolver.DefaultAiChance,
                AmbushResolver.GetEffectiveAiChance(500, 900, false), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_SmallerArmyBump_IgnoresSuppliedChance()
        {
            // When the AI army is smaller the 15% bump wins over the supplied base chance.
            Assert.Equal(AmbushResolver.AiSmallerArmyChance,
                AmbushResolver.GetEffectiveAiChance(2000, 1000, false, 0.02), Precision);
        }

        [Fact]
        public void GetEffectiveAiChance_ClampsToOne_WhenChanceTimesMultiplierExceedsOne()
        {
            // AI not smaller, so the supplied 0.5 is used: 0.5 * 3 = 1.5 -> clamped to 1.0
            Assert.Equal(1.0, AmbushResolver.GetEffectiveAiChance(1000, 2000, true, 0.5), Precision);
        }
    }
}
