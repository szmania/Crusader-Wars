using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: the x3 stationary-defender multiplier.
    ///
    /// A side that was standing still when it was attacked is three times as likely to be
    /// ambushed. The multiplier stacks on top of the AI-smaller-army bump, and the resolved
    /// outcome must report whether it was applied so the battle log can say so.
    /// </summary>
    public class AmbushStationaryMultiplierTests
    {
        private const int Precision = 6;

        [Fact]
        public void StationaryMultiplier_IsThree()
        {
            Assert.Equal(3.0, AmbushResolver.StationaryMultiplier, Precision);
        }

        [Fact]
        public void PlayerChance_Triples_WhenAiSideWasStationary()
        {
            double baseChance = AmbushResolver.GetEffectivePlayerChance(false);
            double stationaryChance = AmbushResolver.GetEffectivePlayerChance(true);

            Assert.Equal(baseChance * AmbushResolver.StationaryMultiplier, stationaryChance, Precision);
        }

        [Fact]
        public void AiChance_Triples_WhenPlayerSideWasStationary()
        {
            double baseChance = AmbushResolver.GetEffectiveAiChance(1000, 1000, false);
            double stationaryChance = AmbushResolver.GetEffectiveAiChance(1000, 1000, true);

            Assert.Equal(baseChance * AmbushResolver.StationaryMultiplier, stationaryChance, Precision);
        }

        [Fact]
        public void AiChance_Triples_OnTopOfSmallerArmyBump_WhenPlayerSideWasStationary()
        {
            // AI smaller (0.15) then stationary x3 => 0.45
            Assert.Equal(0.45, AmbushResolver.GetEffectiveAiChance(2000, 1000, true), Precision);
        }

        [Fact]
        public void Resolve_ReportsStationaryApplied_ForPlayerAmbush_WhenAiSideStationary()
        {
            var rng = new StubRandom(new[] { 0.0 }); // player roll succeeds

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, true, random: rng);

            Assert.Equal(AmbushSide.Player, outcome.Side);
            Assert.True(outcome.StationaryApplied);
            Assert.Equal(0.15, outcome.EffectiveChance, Precision);
        }

        [Fact]
        public void Resolve_ReportsStationaryNotApplied_ForPlayerAmbush_WhenAiSideMoving()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.Player, outcome.Side);
            Assert.False(outcome.StationaryApplied);
            Assert.Equal(0.05, outcome.EffectiveChance, Precision);
        }

        [Fact]
        public void Resolve_ReportsStationaryApplied_ForAiAmbush_WhenPlayerSideStationary()
        {
            // No stance => the player roll is skipped, so the first draw is the AI roll.
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, false, true, false, random: rng);

            Assert.Equal(AmbushSide.Ai, outcome.Side);
            Assert.True(outcome.StationaryApplied);
            Assert.Equal(0.15, outcome.EffectiveChance, Precision);
        }

        [Fact]
        public void Resolve_ReportsStationaryNotApplied_ForAiAmbush_WhenPlayerSideMoving()
        {
            var rng = new StubRandom(new[] { 0.0 });

            var outcome = AmbushResolver.Resolve(1000, 1000, false, false, false, random: rng);

            Assert.Equal(AmbushSide.Ai, outcome.Side);
            Assert.False(outcome.StationaryApplied);
            Assert.Equal(0.05, outcome.EffectiveChance, Precision);
        }

        [Fact]
        public void Resolve_NoAmbush_HasZeroChanceAndNoStationaryFlag()
        {
            var rng = new StubRandom(new[] { 0.99, 0.99 });

            var outcome = AmbushResolver.Resolve(1000, 1000, true, false, false, random: rng);

            Assert.Equal(AmbushSide.None, outcome.Side);
            Assert.False(outcome.IsAmbush);
            Assert.Equal(0.0, outcome.EffectiveChance, Precision);
            Assert.False(outcome.StationaryApplied);
        }
    }
}
