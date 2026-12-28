using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 11: the roll contract through AmbushResolver.Resolve.
    /// Mutual exclusion: the player branch returns BEFORE the AI roll is drawn
    /// (asserted via StubRandom.CallCount); a zero player chance (stance off)
    /// skips the player roll entirely; zero/negative soldiers return None with
    /// no draws. The corrected stationary mapping: "player" boosts the PLAYER's
    /// chance, "ai" boosts the AI's - never the victim's.
    /// </summary>
    public class AmbushRollTests
    {
        // ---------------- Stance gating ----------------

        [Fact]
        public void NoStance_PlayerNeverAmbushes_EvenOnGuaranteedRoll()
        {
            // The AI roll (drawn second) gets the guaranteed value and ambushes.
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: false,
                random: new StubRandom(0.0));

            Assert.Equal(AmbushSide.Ai, roll);
        }

        [Fact]
        public void NoStance_PlayerRollIsSkipped_ButAiRollIsDrawn()
        {
            // No stance -> zero player chance -> the player roll is never drawn;
            // the AI chance (5%) is still live, so exactly ONE draw is burned.
            var random = new StubRandom(1.0); // 1.0 fails every chance check
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: false,
                random: random);

            Assert.Equal(AmbushSide.None, roll);
            Assert.Equal(1, random.CallCount);
        }

        [Fact]
        public void WithStance_PlayerRollIsDrawn_First()
        {
            // Stance ON: the player roll burns the first draw even when it fails.
            var random = new StubRandom(1.0, 1.0); // both rolls fail
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: true,
                random: random);

            Assert.Equal(AmbushSide.None, roll);
            Assert.Equal(2, random.CallCount);
        }

        // ---------------- Mutual exclusion / tie-break ----------------

        [Fact]
        public void PlayerWinsTies_WhenBothRollsWouldSucceed()
        {
            // Both rolls would succeed (0.0 < every chance); the player branch
            // returns BEFORE the AI roll is drawn -> only ONE draw consumed.
            var random = new StubRandom(0.0);
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: true,
                random: random);

            Assert.Equal(AmbushSide.Player, roll);
            Assert.Equal(1, random.CallCount);
        }

        [Fact]
        public void FailedPlayerRoll_FallsThroughToAi()
        {
            // Player roll fails (1.0), AI roll succeeds (0.0).
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: true,
                random: new StubRandom(1.0, 0.0));

            Assert.Equal(AmbushSide.Ai, roll);
        }

        // ---------------- Sad paths ----------------

        [Theory]
        [InlineData(0, 100)]
        [InlineData(100, 0)]
        [InlineData(-1, 100)]
        [InlineData(100, -1)]
        [InlineData(0, 0)]
        public void ZeroOrNegativeSoldiers_ReturnsNone_WithNoDraws(int playerSoldiers, int aiSoldiers)
        {
            var random = new StubRandom(0.0); // would guarantee every roll
            var roll = AmbushResolver.Resolve(
                playerSoldiers, aiSoldiers,
                stationarySide: "player", playerStance: true,
                random: random);

            Assert.Equal(AmbushSide.None, roll);
            Assert.Equal(0, random.CallCount);
        }

        // ---------------- Corrected stationary mapping ----------------

        [Fact]
        public void StationarySidePlayer_BoostsPlayerChance_NotTheAi()
        {
            // "player" stationary + player stance ON, player army smaller: the
            // player's effective chance is 45%, so a roll of 0.40 is a SUCCESS for
            // the player. If the multiplier had (wrongly) been given to the victim's
            // OPPONENT mapping, the player chance would be 15% and 0.40 would fail.
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 200,
                stationarySide: "player", playerStance: true,
                random: new StubRandom(0.40));

            Assert.Equal(AmbushSide.Player, roll);
        }

        [Fact]
        public void StationarySidePlayer_AtValueAboveFifteenPercent_IsStillAPlayerAmbush()
        {
            // Proves the stationary multiplier is on the PLAYER: 0.30 fails a bare
            // 15% smaller-army chance but succeeds at the 45% stationary+smaller one.
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 200,
                stationarySide: "player", playerStance: true,
                random: new StubRandom(0.30));

            Assert.Equal(AmbushSide.Player, roll);
        }

        [Fact]
        public void StationarySideAi_BoostsAiChance_NotThePlayer()
        {
            // "ai" stationary + AI army smaller: AI chance 45%, so 0.40 is an AI
            // ambush. The player (larger, no stance... stance ON here but roll fails
            // at 1.0) is NOT boosted by the AI's stationary marker.
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 200, aiSoldiers: 100,
                stationarySide: "ai", playerStance: true,
                random: new StubRandom(1.0, 0.40));

            Assert.Equal(AmbushSide.Ai, roll);
        }

        [Fact]
        public void StationarySideAi_DoesNotBoostThePlayer()
        {
            // "ai" stationary: the player's chance stays at the bare 5% base (equal
            // armies -> neither smaller), so a 0.30 roll FAILS for the player and
            // falls through to the AI (whose roll at 1.0 also fails -> None).
            var random = new StubRandom(0.30, 1.0);
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: "ai", playerStance: true,
                random: random);

            Assert.Equal(AmbushSide.None, roll);
            Assert.Equal(2, random.CallCount); // both rolls were drawn
        }

        // ---------------- Equal armies -> base chances ----------------

        [Fact]
        public void EqualArmies_NeitherIsSmaller_BaseChanceApplies()
        {
            // Equal armies: the player's chance is the bare 5% base, so 0.10 FAILS;
            // the AI chance is also 5%, so its 1.0 fails -> None after two draws.
            var random = new StubRandom(0.10, 1.0);
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: true,
                random: random);

            Assert.Equal(AmbushSide.None, roll);
            Assert.Equal(2, random.CallCount);
        }

        [Fact]
        public void EqualArmies_BaseChanceSucceeds_AtThreshold()
        {
            // Equal armies + stance ON: 0.04 succeeds the bare 5% player chance.
            var roll = AmbushResolver.Resolve(
                playerSoldiers: 100, aiSoldiers: 100,
                stationarySide: null, playerStance: true,
                random: new StubRandom(0.04));

            Assert.Equal(AmbushSide.Player, roll);
        }
    }
}
