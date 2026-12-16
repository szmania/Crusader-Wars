using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: the AmbushResolver public contract - documented constants, the battle-log side
    /// line, the empty-battle sad paths, and a rate sanity check against the production defaults.
    /// </summary>
    public class AmbushResolverContractTests
    {
        private const int Precision = 6;

        [Fact]
        public void DefaultChances_MatchPhaseSpec()
        {
            Assert.Equal(0.05, AmbushResolver.DefaultPlayerChance, Precision);
            Assert.Equal(0.05, AmbushResolver.DefaultAiChance, Precision);
            Assert.Equal(0.15, AmbushResolver.AiSmallerArmyChance, Precision);
        }

        [Fact]
        public void AmbushOutcome_IsAmbush_IsTrueForBothAmbusherSides()
        {
            Assert.True(new AmbushResolver.AmbushOutcome(AmbushSide.Player, 0.05, false).IsAmbush);
            Assert.True(new AmbushResolver.AmbushOutcome(AmbushSide.Ai, 0.05, false).IsAmbush);
        }

        [Fact]
        public void AmbushOutcome_IsAmbush_IsFalseForNoAmbush()
        {
            Assert.False(new AmbushResolver.AmbushOutcome(AmbushSide.None, 0.0, false).IsAmbush);
        }

        [Theory]
        [InlineData(AmbushSide.Player, "[AMBUSH] Player ambushed AI army")]
        [InlineData(AmbushSide.Ai, "[AMBUSH] AI ambushed player army")]
        [InlineData(AmbushSide.None, "")]
        public void DescribeSide_ReturnsExpectedLogLine(AmbushSide side, string expected)
        {
            Assert.Equal(expected, AmbushResolver.DescribeSide(side));
        }

        [Fact]
        public void Resolve_ZeroPlayerSoldiers_ReturnsNoneWithoutRolling()
        {
            var rng = new StubRandom(new[] { 0.0, 0.0 });

            var outcome = AmbushResolver.Resolve(0, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.None, outcome.Side);
            Assert.Equal(0, rng.CallCount);
        }

        [Fact]
        public void Resolve_ZeroAiSoldiers_ReturnsNoneWithoutRolling()
        {
            var rng = new StubRandom(new[] { 0.0, 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 0, true, false, false, random: rng);

            Assert.Equal(AmbushSide.None, outcome.Side);
            Assert.Equal(0, rng.CallCount);
        }

        [Fact]
        public void Resolve_NegativeSoldiers_ReturnsNoneWithoutRolling()
        {
            var rng = new StubRandom(new[] { 0.0, 0.0 });

            var outcome = AmbushResolver.Resolve(-500, -500, true, false, false, random: rng);

            Assert.Equal(AmbushSide.None, outcome.Side);
            Assert.Equal(0, rng.CallCount);
        }

        [Fact]
        public void Resolve_ObservedPlayerRateMatchesDefaultFivePercent()
        {
            // Seeded RNG keeps this deterministic; aiChance 0 isolates the player rate.
            var rng = new Random(12345);
            const int trials = 20000;
            int ambushes = 0;

            for (int i = 0; i < trials; i++)
            {
                if (AmbushResolver.Resolve(1000, 1000, true, false, false,
                        aiChance: 0.0, random: rng).Side == AmbushSide.Player)
                {
                    ambushes++;
                }
            }

            double observed = (double)ambushes / trials;
            Assert.InRange(observed, 0.035, 0.065);
        }

        [Fact]
        public void Resolve_ObservedPlayerRateMatchesConfiguredFiftyPercent()
        {
            var rng = new Random(98765);
            const int trials = 20000;
            int ambushes = 0;

            for (int i = 0; i < trials; i++)
            {
                if (AmbushResolver.Resolve(1000, 1000, true, false, false,
                        playerChance: 0.5, aiChance: 0.0, random: rng).Side == AmbushSide.Player)
                {
                    ambushes++;
                }
            }

            double observed = (double)ambushes / trials;
            Assert.InRange(observed, 0.47, 0.53);
        }
    }
}
