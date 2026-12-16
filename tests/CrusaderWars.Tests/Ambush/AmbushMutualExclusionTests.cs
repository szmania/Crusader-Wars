using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: at most one side ambushes per battle.
    ///
    /// When both rolls succeed the player takes the ambush, so both sides can never ambush each
    /// other in the same battle. The player branch also returns before the AI roll is drawn,
    /// which <see cref="StubRandom.CallCount"/> confirms.
    /// </summary>
    public class AmbushMutualExclusionTests
    {
        [Fact]
        public void Resolve_WhenBothRollsSucceed_PlayerWinsTheAmbush()
        {
            var rng = new StubRandom(new[] { 0.0, 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.Player, outcome.Side);
        }

        [Fact]
        public void Resolve_WhenPlayerWins_DoesNotDrawTheAiRoll()
        {
            var rng = new StubRandom(new[] { 0.0, 0.0 });

            AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            // The player branch returns before the AI roll is evaluated.
            Assert.Equal(1, rng.CallCount);
        }

        [Fact]
        public void Resolve_WhenPlayerRollFailsAndAiSucceeds_ReturnsAi()
        {
            var rng = new StubRandom(new[] { 0.99, 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.Ai, outcome.Side);
        }

        [Fact]
        public void Resolve_WhenBothRollsFail_ReturnsNone()
        {
            var rng = new StubRandom(new[] { 0.99, 0.99 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.None, outcome.Side);
            Assert.False(outcome.IsAmbush);
        }

        [Fact]
        public void Resolve_PlayerWinsTies_EvenWhenAiChanceIsHigher()
        {
            // AI has the larger chance, but a successful player roll still wins the tie.
            var rng = new StubRandom(new[] { 0.0, 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false,
                playerChance: 0.05, aiChance: 0.90, random: rng);

            Assert.Equal(AmbushSide.Player, outcome.Side);
        }

        [Fact]
        public void Resolve_OnlyEverReportsOneSide_AcrossManyDeterministicRolls()
        {
            // Sweep a grid of roll pairs: the outcome is always exactly one side or none,
            // never a combination, and the player always wins when both rolls succeed.
            double[] rolls = { 0.0, 0.01, 0.04, 0.05, 0.5, 0.99, 1.0 };

            foreach (double playerRoll in rolls)
            {
                foreach (double aiRoll in rolls)
                {
                    var rng = new StubRandom(new[] { playerRoll, aiRoll });
                    var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

                    Assert.True(outcome.Side == AmbushSide.None
                        || outcome.Side == AmbushSide.Player
                        || outcome.Side == AmbushSide.Ai);

                    if (playerRoll < 0.05)
                    {
                        // Player roll succeeded -> player takes it, AI roll never consulted.
                        Assert.Equal(AmbushSide.Player, outcome.Side);
                        Assert.Equal(1, rng.CallCount);
                    }
                }
            }
        }
    }
}
