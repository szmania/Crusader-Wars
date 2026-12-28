using System.Reflection;
using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 7: the ambush side is detected from the CK3 log's advantage
    /// modifiers - the cc_ambush_advantage entry (advantage = 5) appears in the
    /// side's modifier block when that side performed the ambush.
    ///
    /// These tests pin the REAL <c>DataSearch.IdentifyAmbushSide</c> (invoked via
    /// reflection - the method is private) against BattleState:
    ///  - left-block modifier ("Our Advantage") -> player ambusher;
    ///  - right-block modifier ("Their Advantage") -> AI ambusher;
    ///  - absent from both -> no ambush;
    ///  - both sides carrying it -> deferred to BattleProcessor (AmbushSide stays None
    ///    until the tie-break runs, so the detector must not pick a side);
    ///  - siege battles never have an ambusher;
    ///  - ClearBattleState resets the resolved side.
    /// </summary>
    [Collection(nameof(AmbushStaticsCollection))]
    public class DataSearchAmbushMarkerTests
    {
        private static void InvokeIdentifyAmbushSide()
        {
            MethodInfo? method = typeof(DataSearch).GetMethod(
                "IdentifyAmbushSide", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(method); // fails loudly if the detector is renamed/removed
            method!.Invoke(null, Array.Empty<object?>());
        }

        private static void SetSideModifiers(bool left, bool hasAmbush)
        {
            var modifiersType = typeof(DataSearch).Assembly.GetType("CrusaderWars.armies.Modifiers")!;
            // Build modifier text with/without the ambush advantage entry.
            string text = hasAmbush
                ? "cc_ambush_advantage_modifier: !advantage_icon!positive_value +5!!"
                : "cc_victorious_momentum_modifier: !advantage_icon!positive_value +2!!";
            var modifiers = Activator.CreateInstance(modifiersType, text)!;

            var sideType = typeof(DataSearch).Assembly.GetType(
                left ? "CrusaderWars.CK3LogData+LeftSide" : "CrusaderWars.CK3LogData+RightSide")!;
            MethodInfo? setModifiers = sideType.GetMethod("SetModifiers", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(setModifiers);
            setModifiers!.Invoke(null, new object?[] { modifiers });
        }

        private static void ResetBattle()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
        }

        [Fact]
        public void LeftBlockModifier_SetsPlayerAmbusher()
        {
            // The left block is the player's side ("Our Advantage").
            ResetBattle();
            SetSideModifiers(left: true, hasAmbush: true);
            SetSideModifiers(left: false, hasAmbush: false);

            InvokeIdentifyAmbushSide();

            Assert.Equal(AmbushSide.Player, BattleState.AmbushSide);
        }

        [Fact]
        public void RightBlockModifier_SetsAiAmbusher()
        {
            // The right block is the enemy's side ("Their Advantage").
            ResetBattle();
            SetSideModifiers(left: true, hasAmbush: false);
            SetSideModifiers(left: false, hasAmbush: true);

            InvokeIdentifyAmbushSide();

            Assert.Equal(AmbushSide.Ai, BattleState.AmbushSide);
        }

        [Fact]
        public void NoModifierOnEitherSide_SetsNoAmbush()
        {
            ResetBattle();
            SetSideModifiers(left: true, hasAmbush: false);
            SetSideModifiers(left: false, hasAmbush: false);

            InvokeIdentifyAmbushSide();

            Assert.Equal(AmbushSide.None, BattleState.AmbushSide);
        }

        [Fact]
        public void BothSidesCarryModifier_DetectorDefersToBattleProcessor()
        {
            // The percentage tie-break needs army sizes, which are only known after
            // the save file is read - so the detector must NOT pick a side here.
            ResetBattle();
            SetSideModifiers(left: true, hasAmbush: true);
            SetSideModifiers(left: false, hasAmbush: true);

            InvokeIdentifyAmbushSide();

            Assert.Equal(AmbushSide.None, BattleState.AmbushSide);
        }

        [Fact]
        public void SiegeBattle_NeverHasAnAmbusher()
        {
            ResetBattle();
            BattleState.IsSiegeBattle = true;
            SetSideModifiers(left: true, hasAmbush: true);
            SetSideModifiers(left: false, hasAmbush: true);

            InvokeIdentifyAmbushSide();

            Assert.Equal(AmbushSide.None, BattleState.AmbushSide);
        }

        [Fact]
        public void ClearBattleState_ResetsAmbushSide()
        {
            ResetBattle();
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";

            BattleState.ClearBattleState();

            Assert.Equal(AmbushSide.None, BattleState.AmbushSide);
            Assert.Null(BattleState.AmbushAmbusherCombatSide);
        }
    }
}
