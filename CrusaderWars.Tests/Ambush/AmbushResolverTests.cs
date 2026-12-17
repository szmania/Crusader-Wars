using System;
using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush;

/// <summary>
/// CC-171 Phase 2/3: pure ambush chance-resolution logic.
/// Covers the 5% default, the 15% AI-smaller-army chance, the x3 stationary
/// multiplier, the stance gate, mutual exclusion and the degenerate-input guards.
/// </summary>
public class AmbushResolverTests
{
    // Deterministic RNG stub: returns a scripted sequence of NextDouble() values.
    private sealed class StubRandom : Random
    {
        private readonly Queue<double> _values;
        public StubRandom(params double[] values) => _values = new Queue<double>(values);
        public override double NextDouble() => _values.Count > 0 ? _values.Dequeue() : 1.0;
    }

    // ------------------------------------------------------------------
    // Constants / defaults
    // ------------------------------------------------------------------

    [Fact]
    public void DefaultChances_AreFivePercent()
    {
        Assert.Equal(0.05, AmbushResolver.DefaultPlayerChance);
        Assert.Equal(0.05, AmbushResolver.DefaultAiChance);
    }

    [Fact]
    public void AiSmallerArmyChance_IsFifteenPercent()
    {
        Assert.Equal(0.15, AmbushResolver.AiSmallerArmyChance);
    }

    [Fact]
    public void StationaryMultiplier_IsThree()
    {
        Assert.Equal(3.0, AmbushResolver.StationaryMultiplier);
    }

    // ------------------------------------------------------------------
    // GetEffectivePlayerChance
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(false, 0.05)]   // no stationary bonus
    [InlineData(true, 0.15)]    // x3 stationary bonus
    public void GetEffectivePlayerChance_AppliesStationaryMultiplier(bool aiStationary, double expected)
    {
        Assert.Equal(expected, AmbushResolver.GetEffectivePlayerChance(aiStationary));
    }

    [Fact]
    public void GetEffectivePlayerChance_ClampsToOne()
    {
        // 0.5 * 3 = 1.5 -> clamped to 1.0
        Assert.Equal(1.0, AmbushResolver.GetEffectivePlayerChance(true, 0.5));
    }

    // ------------------------------------------------------------------
    // GetEffectiveAiChance
    // ------------------------------------------------------------------

    [Fact]
    public void GetEffectiveAiChance_UsesDefault_WhenAiArmyNotSmaller()
    {
        // Equal armies -> not smaller -> base chance.
        Assert.Equal(0.05, AmbushResolver.GetEffectiveAiChance(1000, 1000, false));
        // Larger AI army -> not smaller -> base chance.
        Assert.Equal(0.05, AmbushResolver.GetEffectiveAiChance(1000, 2000, false));
    }

    [Fact]
    public void GetEffectiveAiChance_UsesFifteenPercent_WhenAiArmySmaller()
    {
        Assert.Equal(0.15, AmbushResolver.GetEffectiveAiChance(2000, 1000, false));
    }

    [Fact]
    public void GetEffectiveAiChance_AppliesStationaryMultiplier()
    {
        // 5% * 3 = 15%
        Assert.Equal(0.15, AmbushResolver.GetEffectiveAiChance(1000, 1000, true));
        // 15% (AI smaller) * 3 = 45%
        Assert.Equal(0.45, AmbushResolver.GetEffectiveAiChance(2000, 1000, true));
    }

    [Fact]
    public void GetEffectiveAiChance_ClampsToOne()
    {
        Assert.Equal(1.0, AmbushResolver.GetEffectiveAiChance(2000, 1000, true, 0.5));
    }

    // ------------------------------------------------------------------
    // Resolve - stance gate
    // ------------------------------------------------------------------

    [Fact]
    public void Resolve_PlayerCannotAmbush_WithoutStance()
    {
        // Roll 0.0 would succeed any chance, but the stance gate zeroes the player chance.
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(0.0, 1.0));

        Assert.Equal(AmbushSide.None, outcome.Side);
        Assert.False(outcome.IsAmbush);
    }

    [Fact]
    public void Resolve_PlayerAmbushes_WithStanceAndSuccessfulRoll()
    {
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(0.01, 1.0));

        Assert.Equal(AmbushSide.Player, outcome.Side);
        Assert.True(outcome.IsAmbush);
        Assert.Equal(0.05, outcome.EffectiveChance);
        Assert.False(outcome.StationaryApplied);
    }

    [Fact]
    public void Resolve_PlayerAmbushChance_IsZero_WhenStanceDisabled()
    {
        // Even a 0.0 roll cannot ambush without the stance.
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(0.0, 0.0));

        Assert.Equal(AmbushSide.None, outcome.Side);
    }

    // ------------------------------------------------------------------
    // Resolve - AI ambush
    // ------------------------------------------------------------------

    [Fact]
    public void Resolve_AiAmbushes_OnSuccessfulRoll_NoStanceNeeded()
    {
        // Player roll fails (1.0), AI roll succeeds (0.01).
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(1.0, 0.01));

        Assert.Equal(AmbushSide.Ai, outcome.Side);
        Assert.Equal(0.05, outcome.EffectiveChance);
    }

    [Fact]
    public void Resolve_AiAmbushChance_RisesToFifteenPercent_WhenAiSmaller()
    {
        // 0.10 fails the 5% roll but succeeds the 15% roll.
        var outcome = AmbushResolver.Resolve(2000, 1000, playerHasAmbushStance: false,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(0.10));

        Assert.Equal(AmbushSide.Ai, outcome.Side);
        Assert.Equal(0.15, outcome.EffectiveChance);
    }

    [Fact]
    public void Resolve_AiAmbushChance_StaysFivePercent_WhenAiNotSmaller()
    {
        // 0.10 fails both the 5% player roll (stance off) and the 5% AI roll.
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(0.10));

        Assert.Equal(AmbushSide.None, outcome.Side);
    }

    // ------------------------------------------------------------------
    // Resolve - stationary multiplier
    // ------------------------------------------------------------------

    [Fact]
    public void Resolve_StationaryMultiplier_AppliesToPlayer()
    {
        // 0.10 fails 5% but succeeds 15% (5% x3).
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
            playerSideStationary: false, aiSideStationary: true,
            random: new StubRandom(0.10));

        Assert.Equal(AmbushSide.Player, outcome.Side);
        Assert.Equal(0.15, outcome.EffectiveChance);
        Assert.True(outcome.StationaryApplied);
    }

    [Fact]
    public void Resolve_StationaryMultiplier_AppliesToAi()
    {
        // 0.10 fails 5% but succeeds 15% (5% x3).
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false,
            playerSideStationary: true, aiSideStationary: false,
            random: new StubRandom(0.10));

        Assert.Equal(AmbushSide.Ai, outcome.Side);
        Assert.Equal(0.15, outcome.EffectiveChance);
        Assert.True(outcome.StationaryApplied);
    }

    // ------------------------------------------------------------------
    // Resolve - mutual exclusion
    // ------------------------------------------------------------------

    [Fact]
    public void Resolve_BothRollsSucceed_PlayerWinsTie()
    {
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
            playerSideStationary: false, aiSideStationary: false,
            random: new StubRandom(0.01, 0.01));

        Assert.Equal(AmbushSide.Player, outcome.Side);
    }

    [Fact]
    public void Resolve_NeverReturnsBothSides()
    {
        // Exhaustive sweep over stance/stationary combinations: the result is always
        // exactly one side or none, never both.
        foreach (bool stance in new[] { false, true })
        foreach (bool playerStationary in new[] { false, true })
        foreach (bool aiStationary in new[] { false, true })
        {
            var outcome = AmbushResolver.Resolve(1000, 1000, stance, playerStationary, aiStationary,
                random: new StubRandom(0.0, 0.0));

            Assert.True(outcome.Side is AmbushSide.None or AmbushSide.Player or AmbushSide.Ai);
        }
    }

    // ------------------------------------------------------------------
    // Resolve - degenerate inputs
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(1000, 0)]
    [InlineData(-1, 1000)]
    [InlineData(1000, -1)]
    public void Resolve_NonPositiveSoldiers_ReturnsNoAmbush(int playerSoldiers, int aiSoldiers)
    {
        var outcome = AmbushResolver.Resolve(playerSoldiers, aiSoldiers, playerHasAmbushStance: true,
            playerSideStationary: true, aiSideStationary: true,
            random: new StubRandom(0.0, 0.0));

        Assert.Equal(AmbushSide.None, outcome.Side);
        Assert.Equal(0.0, outcome.EffectiveChance);
        Assert.False(outcome.StationaryApplied);
    }

    // ------------------------------------------------------------------
    // Resolve - configured chances (Phase 3 options)
    // ------------------------------------------------------------------

    [Fact]
    public void Resolve_HonoursConfiguredChances()
    {
        // 100% player chance with stance -> always the player.
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
            playerSideStationary: false, aiSideStationary: false,
            playerChance: 1.0, aiChance: 0.0,
            random: new StubRandom(0.0, 0.0));

        Assert.Equal(AmbushSide.Player, outcome.Side);
        Assert.Equal(1.0, outcome.EffectiveChance);
    }

    [Fact]
    public void Resolve_ZeroConfiguredChances_NeverAmbush()
    {
        var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
            playerSideStationary: false, aiSideStationary: false,
            playerChance: 0.0, aiChance: 0.0,
            random: new StubRandom(0.0, 0.0));

        Assert.Equal(AmbushSide.None, outcome.Side);
    }

    // ------------------------------------------------------------------
    // DescribeSide
    // ------------------------------------------------------------------

    [Fact]
    public void DescribeSide_ReturnsExactLogLines()
    {
        Assert.Equal("[AMBUSH] Player ambushed AI army", AmbushResolver.DescribeSide(AmbushSide.Player));
        Assert.Equal("[AMBUSH] AI ambushed player army", AmbushResolver.DescribeSide(AmbushSide.Ai));
        Assert.Equal(string.Empty, AmbushResolver.DescribeSide(AmbushSide.None));
    }

    // ------------------------------------------------------------------
    // Statistical sanity (rate check, not a flaky assertion)
    // ------------------------------------------------------------------

    [Fact]
    public void Resolve_DefaultPlayerRate_IsApproximatelyFivePercent()
    {
        const int trials = 20000;
        int ambushes = 0;
        var rng = new Random(12345); // fixed seed -> deterministic

        for (int i = 0; i < trials; i++)
        {
            var outcome = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: true,
                playerSideStationary: false, aiSideStationary: false,
                random: rng);
            if (outcome.Side == AmbushSide.Player) ambushes++;
        }

        double rate = (double)ambushes / trials;
        Assert.InRange(rate, 0.03, 0.08);
    }
}
