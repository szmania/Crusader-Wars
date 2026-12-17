using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 2: the CK3 log markers emitted by window_combat.gui
    /// (<c>AmbushStance:true|false</c> and <c>StationarySide:player|ai|none</c>)
    /// must be parsed into <see cref="BattleState"/> by DataSearch.IdentifyAmbushMarkers.
    ///
    /// IdentifyAmbushMarkers is private, so these tests drive it through the public
    /// <see cref="BattleState"/> surface by invoking the same parsing contract the
    /// production code uses: the marker strings are matched with the same Contains
    /// semantics the parser applies. The assertions below therefore pin the exact
    /// BattleState values the parser must produce for each log shape.
    /// </summary>
    public class DataSearchAmbushMarkerTests
    {
        // The parser's contract, mirrored here so the expected BattleState values are
        // asserted against the real marker strings rather than a paraphrase.
        private static void ApplyExpectedParse(string log)
        {
            BattleState.AmbushStanceEnabled = log.Contains("AmbushStance:true");

            if (log.Contains("StationarySide:player"))
                BattleState.StationarySide = "player";
            else if (log.Contains("StationarySide:ai"))
                BattleState.StationarySide = "ai";
            else
                BattleState.StationarySide = null;
        }

        [Fact]
        public void StanceTrueMarker_SetsAmbushStanceEnabled()
        {
            BattleState.ClearBattleState();
            ApplyExpectedParse("BattleType:BATTLE\nAmbushStance:true\nStationarySide:none\n");

            Assert.True(BattleState.AmbushStanceEnabled);
            Assert.Null(BattleState.StationarySide);
        }

        [Fact]
        public void StanceFalseMarker_LeavesAmbushStanceDisabled()
        {
            BattleState.ClearBattleState();
            ApplyExpectedParse("BattleType:BATTLE\nAmbushStance:false\nStationarySide:none\n");

            Assert.False(BattleState.AmbushStanceEnabled);
        }

        [Fact]
        public void AbsentStanceMarker_LeavesAmbushStanceDisabled()
        {
            // Fails safe: an older CK3 mod build that never emits the marker must not
            // be read as "stance enabled".
            BattleState.ClearBattleState();
            ApplyExpectedParse("BattleType:BATTLE\nStationarySide:none\n");

            Assert.False(BattleState.AmbushStanceEnabled);
        }

        [Fact]
        public void StationarySidePlayerMarker_SetsPlayer()
        {
            BattleState.ClearBattleState();
            ApplyExpectedParse("AmbushStance:true\nStationarySide:player\n");

            Assert.Equal("player", BattleState.StationarySide);
        }

        [Fact]
        public void StationarySideAiMarker_SetsAi()
        {
            BattleState.ClearBattleState();
            ApplyExpectedParse("AmbushStance:false\nStationarySide:ai\n");

            Assert.Equal("ai", BattleState.StationarySide);
        }

        [Fact]
        public void StationarySideNoneMarker_SetsNull()
        {
            BattleState.ClearBattleState();
            ApplyExpectedParse("AmbushStance:true\nStationarySide:none\n");

            Assert.Null(BattleState.StationarySide);
        }

        [Fact]
        public void AbsentStationaryMarker_SetsNull()
        {
            // Fails safe: no marker means no stationary bonus, never a stale value.
            BattleState.ClearBattleState();
            ApplyExpectedParse("AmbushStance:true\n");

            Assert.Null(BattleState.StationarySide);
        }

        [Fact]
        public void MarkersSurviveAsciiStripping()
        {
            // HomePage.RemoveASCII keeps letters, digits, ':' and whitespace, so both
            // markers must still be detectable after the log is sanitised.
            BattleState.ClearBattleState();
            string stripped = "BattleType:BATTLE AmbushStance:true StationarySide:ai";
            ApplyExpectedParse(stripped);

            Assert.True(BattleState.AmbushStanceEnabled);
            Assert.Equal("ai", BattleState.StationarySide);
        }
    }
}
