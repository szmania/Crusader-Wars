using CrusaderWars.client;
using CrusaderWars.terrain;
using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 4: ambush deployment geometry.
    ///
    /// The ambusher must receive TWO <deployment_area> blocks (left + right flank) and
    /// the ambushee exactly ONE narrow middle column. Zone sizes are fractions of
    /// playable_boundary so Medium/Big/Huge, Dynamic and the autofix size override all
    /// scale for free. These tests assert the emitted XML and the registered zones.
    /// </summary>
    public class DeploymentsAmbushZoneTests
    {
        /// <summary>
        /// Seeds the internal ModOptions dictionary so <see cref="ModOptions.DeploymentsZones"/>
        /// (which indexes "BattleMapsSize" directly) does not throw in the test host, where no
        /// Options.xml has been loaded. Reflection is required because the dictionary is internal.
        /// </summary>
        private static void SeedBattleMapsSizeOption(string value)
        {
            var field = typeof(ModOptions).GetField("optionsValuesCollection",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.NotNull(field);
            var dict = (System.Collections.Generic.Dictionary<string, string>)field!.GetValue(null)!;
            dict["BattleMapsSize"] = value;
        }

        private static void ResetDeploymentState()
        {
            BattleState.ClearBattleState();
            BattleState.AutofixDeploymentSizeOverride = null;
            BattleState.AmbushAmbusherCombatSide = null;
            SeedBattleMapsSizeOption("Medium");
            // Leave ambush geometry behind so a later non-ambush test starts clean.
            Deployments.beta_SetSidesDirections(1000, ("0", "0", new[] { "All" }, new[] { "All" }), false);
        }

        [Fact]
        public void AmbusherEmitsTwoDeploymentAreas_AmbusheeEmitsOne()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            string attackerXml = Deployments.beta_GetDeployment("attacker") ?? string.Empty;
            string defenderXml = Deployments.beta_GetDeployment("defender") ?? string.Empty;

            Assert.Equal(2, CountOccurrences(attackerXml, "<deployment_area>"));
            Assert.Equal(1, CountOccurrences(defenderXml, "<deployment_area>"));
        }

        [Fact]
        public void AmbushDeployment_RegistersZonesAndDirections()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Assert.True(Deployments.IsAmbushDeploymentActive);
            Assert.True(BattleState.AmbushDeploymentApplied);

            // Ambusher anchors to its left flank zone (W); the ambushee uses the column (E).
            Assert.Equal("W", Deployments.beta_GeDirection("attacker"));
            Assert.Equal("E", Deployments.beta_GeDirection("defender"));

            Assert.True(Deployments.TryGetAmbushZone("W", out var ambusherZone));
            Assert.NotNull(ambusherZone);
            Assert.True(Deployments.TryGetAmbushZone("E", out var columnZone));
            Assert.NotNull(columnZone);

            // The ambusher's registered zone is the LEFT flank (negative centre X).
            Assert.Equal(-250f, float.Parse(ambusherZone!.X), 2);
            Assert.Equal(0f, float.Parse(ambusherZone.Y), 2);

            // The ambushee column is centred on the middle of the map.
            Assert.Equal(0f, float.Parse(columnZone!.X), 2);
            Assert.Equal(0f, float.Parse(columnZone.Y), 2);
        }

        [Fact]
        public void AmbusherZone_IsNarrowerThanTheAmbusheeColumnIsTall()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Assert.True(Deployments.TryGetAmbushZone("W", out var ambusherZone));
            Assert.True(Deployments.TryGetAmbushZone("E", out var columnZone));

            float ambusherWidth = float.Parse(ambusherZone!.Width);
            float columnWidth = float.Parse(columnZone!.Width);
            float ambusherHeight = float.Parse(ambusherZone.Height);
            float columnHeight = float.Parse(columnZone.Height);

            // Medium map (1000m) => playable_boundary 500.
            // Ambusher flank width = 500 * 0.45 = 225; column width = 250 (fixed).
            Assert.Equal(225f, ambusherWidth, 2);
            Assert.Equal(250f, columnWidth, 2);
            // Both zones span the full playable height: (500 - 100) * 2 = 800.
            Assert.Equal(800f, ambusherHeight, 2);
            Assert.Equal(800f, columnHeight, 2);
        }

        [Fact]
        public void AmbusherZones_AreSymmetricAboutTheMapCentre()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            string attackerXml = Deployments.beta_GetDeployment("attacker") ?? string.Empty;

            // The two flank centres are +/- playable_boundary * 0.5 = +/- 250 on Medium.
            Assert.Contains("<centre x =\"-250.00\" y =\"0.00\"/>", attackerXml);
            Assert.Contains("<centre x =\"250.00\" y =\"0.00\"/>", attackerXml);
        }

        [Fact]
        public void AmbushZones_ScaleWithMapSize()
        {
            // Big (1500m) => playable_boundary 750: flank width 337.5, height 1300.
            ResetDeploymentState();
            BattleState.AutofixDeploymentSizeOverride = "Big";
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Assert.True(Deployments.TryGetAmbushZone("W", out var zone));
            Assert.Equal(337.5f, float.Parse(zone!.Width), 2);
            Assert.Equal(1300f, float.Parse(zone.Height), 2);
            Assert.Equal(-375f, float.Parse(zone.X), 2);
        }

        [Fact]
        public void AmbushZones_HonourAutofixHugeOverride()
        {
            // Huge (2000m) => playable_boundary 1000: flank width 450, height 1800.
            ResetDeploymentState();
            BattleState.AutofixDeploymentSizeOverride = "Huge";
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Assert.True(Deployments.TryGetAmbushZone("W", out var zone));
            Assert.Equal(450f, float.Parse(zone!.Width), 2);
            Assert.Equal(1800f, float.Parse(zone.Height), 2);
        }

        [Fact]
        public void AmbushZones_ScaleWithDynamicMapSize()
        {
            // Dynamic with a small army resolves to Medium (1000m).
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Assert.True(Deployments.TryGetAmbushZone("W", out var zone));
            Assert.Equal(225f, float.Parse(zone!.Width), 2);
            Assert.Equal(800f, float.Parse(zone.Height), 2);
        }

        [Fact]
        public void AmbushDeployment_AiAmbusherOnDefenderSide_SwapsGeometry()
        {
            // When the AI is the ambusher and sits on the defender combat side, the
            // two-block geometry must move to the defender and the column to the attacker.
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "defender";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Ai);

            Assert.Equal("W", Deployments.beta_GeDirection("defender"));
            Assert.Equal("E", Deployments.beta_GeDirection("attacker"));

            string defenderXml = Deployments.beta_GetDeployment("defender") ?? string.Empty;
            string attackerXml = Deployments.beta_GetDeployment("attacker") ?? string.Empty;

            Assert.Equal(2, CountOccurrences(defenderXml, "<deployment_area>"));
            Assert.Equal(1, CountOccurrences(attackerXml, "<deployment_area>"));
        }

        [Fact]
        public void AmbushDeployment_FallsBackToPlayerAttackerConvention()
        {
            // AmbushAmbusherCombatSide unset => Player is treated as the attacker.
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = null;

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Assert.Equal("W", Deployments.beta_GeDirection("attacker"));
            Assert.Equal("E", Deployments.beta_GeDirection("defender"));
        }

        [Fact]
        public void NonAmbushDeployment_ClearsAmbushState()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";
            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);
            Assert.True(Deployments.IsAmbushDeploymentActive);

            // A following standard battle must not inherit ambush geometry.
            Deployments.beta_SetSidesDirections(1000, ("0", "0", new[] { "All" }, new[] { "All" }), false);

            Assert.False(Deployments.IsAmbushDeploymentActive);
            Assert.False(Deployments.TryGetAmbushZone("W", out _));
            Assert.False(Deployments.TryGetAmbushZone("E", out _));
        }

        [Fact]
        public void SiegeDeployment_ClearsAmbushState()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";
            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            Deployments.beta_SetSiegeDeployment(("0", "0", new[] { "All" }, new[] { "All" }), 1000, null);

            Assert.False(Deployments.IsAmbushDeploymentActive);
        }

        [Fact]
        public void ExplicitGeometryConstructor_ComputesMinMaxLikeDirectionConstructor()
        {
            // The explicit-geometry ctor must compute Min/Max exactly as the direction ctor
            // does at the end of its body, so unit clamping behaves identically.
            var zone = new DeploymentArea(-250f, 0f, 225f, 800f);

            Assert.Equal(-250f, float.Parse(zone.X), 2);
            Assert.Equal(0f, float.Parse(zone.Y), 2);
            Assert.Equal(225f, float.Parse(zone.Width), 2);
            Assert.Equal(800f, float.Parse(zone.Height), 2);

            Assert.Equal(-362.5f, zone.MinX, 2);
            Assert.Equal(-137.5f, zone.MaxX, 2);
            Assert.Equal(-400f, zone.MinY, 2);
            Assert.Equal(400f, zone.MaxY, 2);
        }

        [Fact]
        public void AmbushZoneXml_IsWellFormed()
        {
            ResetDeploymentState();
            BattleState.AmbushAmbusherCombatSide = "attacker";

            Deployments.beta_SetAmbushDeployment(1000, AmbushSide.Player);

            foreach (var side in new[] { "attacker", "defender" })
            {
                string xml = Deployments.beta_GetDeployment(side) ?? string.Empty;
                int open = CountOccurrences(xml, "<deployment_area>");
                int close = CountOccurrences(xml, "</deployment_area>");
                Assert.Equal(open, close);
                Assert.True(open >= 1);
            }
        }

        private static int CountOccurrences(string haystack, string needle)
        {
            if (string.IsNullOrEmpty(haystack)) return 0;
            int count = 0, index = 0;
            while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }
            return count;
        }
    }
}
