using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 8: the surviving AmbushResolver contract.
    ///
    /// The Phase 7/8 rework retired the chance-roll machinery (stance gating, stationary
    /// x3 multiplier, mutual exclusion, rate sanity) together with the CK3 GUI markers
    /// that fed it (removed from window_combat.gui in stakeholder commit 538c36e4), so
    /// the chance/multiplier/stance/mutual-exclusion test files were deleted along with
    /// the logic they covered. What remains pinned here is the part other components
    /// still depend on: the AmbushSide enum shape and the battle-log side-identification
    /// lines written by BattleProcessor and the data/battle.log header.
    /// </summary>
    public class AmbushResolverContractTests
    {
        [Theory]
        [InlineData(AmbushSide.Player, "[AMBUSH] Player ambushed AI army")]
        [InlineData(AmbushSide.Ai, "[AMBUSH] AI ambushed player army")]
        [InlineData(AmbushSide.None, "")]
        public void DescribeSide_ReturnsExpectedLogLine(AmbushSide side, string expected)
        {
            Assert.Equal(expected, AmbushResolver.DescribeSide(side));
        }

        [Fact]
        public void AmbushSide_Enum_HasExactlyTheThreeDocumentedValues()
        {
            AmbushSide[] values = Enum.GetValues<AmbushSide>();

            Assert.Equal(3, values.Length);
            Assert.Contains(AmbushSide.None, values);
            Assert.Contains(AmbushSide.Player, values);
            Assert.Contains(AmbushSide.Ai, values);
        }
    }
}
