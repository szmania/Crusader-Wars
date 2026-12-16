using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: the player can only ambush when the army-window ambush stance is enabled.
    ///
    /// The AI needs no stance. When the player's effective chance is zero the resolver must not
    /// even burn a random draw on the player roll - that is what <see cref="StubRandom.CallCount"/>
    /// proves here, and it is the difference between "stance off" and "stance on but unlucky".
    /// </summary>
    public class AmbushStanceGatingTests
    {
        [Fact]
        public void Resolve_WithStance_ReturnsPlayer_OnSuccessfulRoll()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true, false, false, random: rng);

            Assert.Equal(AmbushSide.Player, outcome.Side);
            Assert.True(outcome.IsAmbush);
            Assert.Equal(1, rng.CallCount);
        }

        [Fact]
        public void Resolve_WithoutStance_NeverReturnsPlayer_EvenOnGuaranteedRoll()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false, false, false, random: rng);

            Assert.NotEqual(AmbushSide.Player, outcome.Side);
        }

        [Fact]
        public void Resolve_WithoutStance_SkipsPlayerRollEntirely_FirstDrawIsTheAiRoll()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, false, false, false, random: rng);

            // Player chance is 0, so exactly one draw (the AI roll) is consumed.
            Assert.Equal(1, rng.CallCount);
            Assert.Equal(AmbushSide.Ai, outcome.Side);
        }

        [Fact]
        public void Resolve_WithStanceButZeroChance_SkipsPlayerRollEntirely()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false,
                playerChance: 0.0, random: rng);

            Assert.Equal(1, rng.CallCount);
            Assert.Equal(AmbushSide.Ai, outcome.Side);
        }

        [Fact]
        public void Resolve_WithStance_ConsumesPlayerRoll_ThenFallsThroughToAi_OnFailedPlayerRoll()
        {
            var rng = new StubRandom(new[] { 0.99, 0.0 }); // player fails, AI succeeds

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(2, rng.CallCount);
            Assert.Equal(AmbushSide.Ai, outcome.Side);
        }

        [Fact]
        public void Resolve_AiAmbushesWithoutAnyStance()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false, false, false, random: rng);

            Assert.Equal(AmbushSide.Ai, outcome.Side);
            Assert.True(outcome.IsAmbush);
        }

        [Fact]
        public void Resolve_WithStance_PlayerRollFailsAndAiRollFails_ReturnsNone()
        {
            var rng = new StubRandom(new[] { 0.99, 0.99 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.None, outcome.Side);
            Assert.Equal(2, rng.CallCount);
        }
    }
}
