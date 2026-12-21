using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: ambush terrain and ambushee-side restrictions.
    ///
    /// Stakeholder rules pinned here:
    ///  - <see cref="BattleState.IsAmbushTerrain"/>: ambushes are only possible on
    ///    forest, taiga or jungle terrain (any localized spelling the CK3 log emits);
    ///    every other terrain, and unknown/empty terrain, forbids one.
    ///  - <see cref="BattleState.IsAmbusheeSide"/>: in an ambush field battle the
    ///    ambushee (victim) side may bring no siege engines and no deployables; the
    ///    ambusher side is unrestricted. Outside an ambush (no ambush resolved, or a
    ///    siege battle) no side is restricted.
    /// </summary>
    [Collection(nameof(AmbushStaticsCollection))]
    public class AmbushRestrictionTests
    {
        [Theory]
        [InlineData("Forest")]
        [InlineData("Bosque")]
        [InlineData("For\u00eat")]
        [InlineData("Wald")]
        [InlineData("Taiga")]
        [InlineData("Ta\u00efga")]
        [InlineData("Jungle")]
        [InlineData("Selva")]
        [InlineData("Dschungel")]
        public void IsAmbushTerrain_AllowsForestTaigaJungle(string terrain)
        {
            Assert.True(BattleState.IsAmbushTerrain(terrain));
        }

        [Theory]
        [InlineData("Plains")]
        [InlineData("Farmlands")]
        [InlineData("Desert")]
        [InlineData("Hills")]
        [InlineData("Mountains")]
        [InlineData("Steppe")]
        [InlineData("Wetlands")]
        [InlineData("Floodplains")]
        [InlineData("Oasis")]
        [InlineData("Drylands")]
        public void IsAmbushTerrain_ForbidsAllOtherTerrains(string terrain)
        {
            Assert.False(BattleState.IsAmbushTerrain(terrain));
        }

        [Theory]
        [InlineData("")]
        [InlineData("unknown_terrain")]
        public void IsAmbushTerrain_FailsSafeOnUnknownOrEmpty(string terrain)
        {
            // Unknown terrain must never allow an ambush.
            Assert.False(BattleState.IsAmbushTerrain(terrain));
        }

        [Fact]
        public void IsAmbushTerrain_NullForbidsAmbush()
        {
            Assert.False(BattleState.IsAmbushTerrain(null));
        }

        [Fact]
        public void IsAmbushTerrain_IsCaseInsensitive()
        {
            Assert.True(BattleState.IsAmbushTerrain("forest"));
            Assert.True(BattleState.IsAmbushTerrain("JUNGLE"));
        }

        [Fact]
        public void IsAmbusheeSide_OppositeSideIsTheAmbushee()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Assert.False(BattleState.IsAmbusheeSide("attacker")); // ambusher: unrestricted
            Assert.True(BattleState.IsAmbusheeSide("defender"));  // ambushee: restricted
        }

        [Fact]
        public void IsAmbusheeSide_AiAmbusherOnDefenderSide_RestrictsAttacker()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = AmbushSide.Ai;
            BattleState.AmbushAmbusherCombatSide = "defender";

            Assert.False(BattleState.IsAmbusheeSide("defender"));
            Assert.True(BattleState.IsAmbusheeSide("attacker"));
        }

        [Fact]
        public void IsAmbusheeSide_NoAmbush_NeverRestricts()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = AmbushSide.None;
            BattleState.AmbushAmbusherCombatSide = null;

            Assert.False(BattleState.IsAmbusheeSide("attacker"));
            Assert.False(BattleState.IsAmbusheeSide("defender"));
        }

        [Fact]
        public void IsAmbusheeSide_SiegeBattle_NeverRestricts()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = true;
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Assert.False(BattleState.IsAmbusheeSide("defender"));
        }

        [Fact]
        public void IsAmbusheeSide_NullOrEmptySide_NeverRestricts()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Assert.False(BattleState.IsAmbusheeSide(null));
            Assert.False(BattleState.IsAmbusheeSide(""));
        }

        [Fact]
        public void ClearBattleState_ResetsAmbusheeRestrictions()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";

            BattleState.ClearBattleState();

            // After clearing, no side may be treated as the ambushee.
            Assert.False(BattleState.IsAmbusheeSide("defender"));
            Assert.Equal(AmbushSide.None, BattleState.AmbushSide);
        }
    }
}
