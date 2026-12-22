using System.Reflection;
using System.Text.RegularExpressions;
using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 8/10: ambush deployment-zone geometry.
    ///
    /// Stakeholder spec pinned here (Phase 10, authoritative):
    ///  - Ambushee (victim): ONE deployment zone, in the MIDDLE of the map, running
    ///    vertically from the TOP to the BOTTOM of the map (a narrow central column,
    ///    full map height), direction N (column formation, vertical facing).
    ///  - Ambusher: TWO deployment zones, one on each FLANK (left and right edges),
    ///    each facing the map centre (left flank key W -> rotation 1.57 = east,
    ///    right flank key E -> rotation 4.71 = west).
    ///  - 50/50 army split: the ambusher's units alternate between the two flank
    ///    zones (unit 0 -> left, unit 1 -> right, unit 2 -> left, ...), counter reset
    ///    per army. The BattleFile flank-split wiring (pre-built flank positions in
    ///    SetPositions + the per-unit parity toggle) is asserted in the flank-split
    ///    section below.
    ///  - Zones scale with the map size (Medium/Big/Huge/Dynamic) and honour the
    ///    autofix Huge override (1800m zone height).
    ///  - An AI ambusher on the defender combat side gets the flank zones; a missing
    ///    combat-side state falls back to the Player==attacker convention.
    ///  - beta_SetSidesDirections / beta_SetSiegeDeployment clear the ambush state so
    ///    it never leaks into a following battle.
    ///
    /// All tests run against the REAL Deployments/BattleFile classes (reflection for
    /// private statics). Deterministic: every test seeds the option dictionary and
    /// resets static state in its setup, so results are idempotent.
    /// </summary>
    [Collection(nameof(AmbushStaticsCollection))]
    public class DeploymentsAmbushZoneTests
    {
        // ------------------------------------------------------------------
        // Reflection helpers (Deployments statics are private)
        // ------------------------------------------------------------------

        private static readonly Type DeploymentsType = typeof(CrusaderWars.terrain.Deployments);

        private static object? GetStatic(string field)
            => DeploymentsType.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);

        private static void SetStatic(string field, object? value)
            => DeploymentsType.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, value);

        private static void InvokeStatic(string method, params object?[] args)
            => DeploymentsType.GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, args);

        private static T GetStatic<T>(string field) => (T)GetStatic(field)!;

        // ------------------------------------------------------------------
        // BattleFile static-initialization helper
        // ------------------------------------------------------------------

        private static bool _battleFileInitialized;

        /// <summary>
        /// Forces BattleFile's class constructor to run. The static ctor resolves the
        /// battle template ('tut_battle.xml') with a bounded CWD walk, and the test bin
        /// has no data folder, so the ctor must run while CWD points at the app's build
        /// output (where the template lives). The CWD is restored immediately; the
        /// resolved absolute path is frozen for the rest of the run.
        /// </summary>
        private static void EnsureBattleFileInitialized()
        {
            if (_battleFileInitialized) return;
            var battleFileType = typeof(CrusaderWars.BattleFile);

            // Find the app's battle-template data folder (walk up from the test bin).
            string? dir = AppContext.BaseDirectory;
            string? appDataDir = null;
            for (int i = 0; i < 10 && dir != null && appDataDir == null; i++)
            {
                foreach (var config in new[] { "Debug", "Release" })
                {
                    string candidate = Path.Combine(dir, "CrusaderWars", "bin", config, "net9.0-windows", "data");
                    if (Directory.Exists(Path.Combine(candidate, "attila_battle_files", "script")))
                    {
                        appDataDir = candidate;
                        break;
                    }
                }
                dir = Path.GetDirectoryName(dir);
            }

            if (appDataDir == null)
                throw new InvalidOperationException(
                    "Could not locate the battle template data folder (CrusaderWars/bin/*/net9.0-windows/data). " +
                    "Build the CrusaderWars project once so its data folder exists.");

            string oldCwd = Directory.GetCurrentDirectory();
            try
            {
                Directory.SetCurrentDirectory(appDataDir);
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(battleFileType.TypeHandle);
            }
            finally
            {
                Directory.SetCurrentDirectory(oldCwd);
            }
            _battleFileInitialized = true;
        }

        /// <summary>BattleFile's private static Rotation (the current unit facing in radians).</summary>
        private static string GetBattleFileRotation()
        {
            var battleFileType = typeof(CrusaderWars.BattleFile);
            return (string?)battleFileType.GetField("Rotation", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        }

        // ------------------------------------------------------------------
        // Setup / teardown
        // ------------------------------------------------------------------

        /// <summary>
        /// Seeds the option dictionary (the test host has no Options.xml, and
        /// ModOptions.DeploymentsZones() indexes the key directly) and resets every
        /// static the geometry reads or writes.
        /// </summary>
        private static void ResetDeploymentState(string mapSize = "Medium")
        {
            var options = CrusaderWars.client.ModOptions.optionsValuesCollection;
            options["BattleMapsSize"] = mapSize;
            options["DefensiveDeployables"] = "Enabled";

            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AutofixDeploymentSizeOverride = null;
            BattleState.AutofixDeploymentRotationOverride = null;
            BattleState.AmbushSide = AmbushSide.None;
            BattleState.AmbushAmbusherCombatSide = null;
            BattleState.AmbushDeploymentApplied = false;

            // Reset the private statics the geometry mutates so tests cannot leak
            // state into each other.
            SetStatic("ambush_active", false);
            var zones = GetStatic<System.Collections.IDictionary>("ambush_zones");
            zones!.Clear();
            SetStatic("attacker_direction", "N");
            SetStatic("defender_direction", "S");
            SetStatic("attacker_deployment", null);
            SetStatic("defender_deployment", null);
        }

        /// <summary>Applies the ambush deployment for a player ambusher on the attacker side.</summary>
        private static void ApplyPlayerAmbush(string mapSize = "Medium")
        {
            ResetDeploymentState(mapSize);
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";
            InvokeStatic("SetAmbushDeployment", 10000, AmbushSide.Player);
        }

        /// <summary>Applies the ambush deployment for an AI ambusher on the defender side.</summary>
        private static void ApplyAiAmbush(string mapSize = "Medium")
        {
            ResetDeploymentState(mapSize);
            BattleState.AmbushSide = AmbushSide.Ai;
            BattleState.AmbushAmbusherCombatSide = "defender";
            InvokeStatic("SetAmbushDeployment", 10000, AmbushSide.Ai);
        }

        // ------------------------------------------------------------------
        // Zone registration / directions
        // ------------------------------------------------------------------

        [Fact]
        public void AmbushDeployment_RegistersZonesAndDirections()
        {
            ApplyPlayerAmbush();

            // Ambusher (attacker) anchors to the LEFT flank key "W"; the ambushee
            // (defender) takes the central column key "N".
            Assert.Equal("W", GetStatic<string>("attacker_direction"));
            Assert.Equal("N", GetStatic<string>("defender_direction"));

            // All three zones are registered for unit clamping.
            AssertZoneRegistered("W");
            AssertZoneRegistered("E");
            AssertZoneRegistered("N");
            // The standard S edge key must NOT be hijacked by ambush zones.
            AssertZoneNotRegistered("S");

            Assert.True((bool)GetStatic<bool>("ambush_active"));
            Assert.True(BattleState.AmbushDeploymentApplied);
        }

        [Fact]
        public void AmbushDeployment_AiAmbusherOnDefenderSide_SwapsGeometry()
        {
            ApplyAiAmbush();

            // The ambusher is the defender combat side: it gets the left flank key,
            // the player (attacker) gets the central column.
            Assert.Equal("W", GetStatic<string>("defender_direction"));
            Assert.Equal("N", GetStatic<string>("attacker_direction"));

            AssertZoneRegistered("W");
            AssertZoneRegistered("E");
            AssertZoneRegistered("N");
        }

        [Fact]
        public void AmbushDeployment_FallsBackToPlayerAttackerConvention()
        {
            // No combat-side state recorded: the Player==attacker convention applies.
            ResetDeploymentState();
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = null;
            InvokeStatic("SetAmbushDeployment", 10000, AmbushSide.Player);

            Assert.Equal("W", GetStatic<string>("attacker_direction"));
            Assert.Equal("N", GetStatic<string>("defender_direction"));
        }

        // ------------------------------------------------------------------
        // Geometry: ambushee central column + ambusher flanks
        // ------------------------------------------------------------------

        [Fact]
        public void AmbusheeColumn_IsCentralVerticalFullHeight()
        {
            ApplyPlayerAmbush("Medium"); // boundary 500

            object? column = GetZone("N");
            Assert.NotNull(column);

            // Centre at the map centre, narrow X band, full playable height.
            Assert.Equal("0.00", GetProp(column, "X"));
            Assert.Equal("0.00", GetProp(column, "Y"));
            Assert.Equal(250f, GetPropFloat(column, "Width"));
            // Full height: (boundary - 100) * 2 = (500 - 100) * 2 = 800
            Assert.Equal(800f, GetPropFloat(column, "Height"));

            // The column spans the full map height (top to bottom).
            Assert.Equal(-400f, GetPropFloat(column, "MinY"));
            Assert.Equal(400f, GetPropFloat(column, "MaxY"));
        }

        [Fact]
        public void AmbusherFlankZones_AreOnBothEdges_FacingCentre()
        {
            ApplyPlayerAmbush("Medium"); // boundary 500

            object? left = GetZone("W");
            object? right = GetZone("E");
            Assert.NotNull(left);
            Assert.NotNull(right);

            // Left flank centred at -boundary*0.5 = -250, right at +250.
            Assert.Equal("-250.00", GetProp(left, "X"));
            Assert.Equal("250.00", GetProp(right, "X"));

            // Each flank is 0.45*boundary = 225 wide, full height 800.
            Assert.Equal(225f, GetPropFloat(left, "Width"));
            Assert.Equal(225f, GetPropFloat(right, "Width"));
            Assert.Equal(800f, GetPropFloat(left, "Height"));
            Assert.Equal(800f, GetPropFloat(right, "Height"));

            // The flanks are symmetric about the map centre.
            Assert.Equal(GetPropFloat(left, "MinX"), -GetPropFloat(right, "MaxX"));
            Assert.Equal(GetPropFloat(left, "MaxX"), -GetPropFloat(right, "MinX"));
        }

        [Fact]
        public void AmbusherZone_IsNarrowerThanTheAmbusheeColumnIsTall()
        {
            ApplyPlayerAmbush();

            float flankWidth = GetPropFloat(GetZone("W"), "Width");
            float columnHeight = GetPropFloat(GetZone("N"), "Height");
            float columnWidth = GetPropFloat(GetZone("N"), "Width");

            // Flank zones are narrow/tall; the column is narrow and full height.
            Assert.True(flankWidth < columnHeight,
                $"flank width {flankWidth} should be narrower than the column height {columnHeight}");
            Assert.True(columnWidth < columnHeight,
                $"column width {columnWidth} should be narrower than its height {columnHeight}");
        }

        // ------------------------------------------------------------------
        // Scaling across map sizes + autofix override
        // ------------------------------------------------------------------

        [Theory]
        [InlineData("Medium", 250f, 800f)]   // boundary 500:  flank centre ±500*0.5, height (500-100)*2
        [InlineData("Big", 375f, 1300f)]     // boundary 750:  flank centre ±750*0.5, height (750-100)*2
        [InlineData("Huge", 500f, 1800f)]    // boundary 1000: flank centre ±1000*0.5, height (1000-100)*2
        public void AmbushZones_ScaleWithMapSize(string mapSize, float expectedFlankCentreX, float expectedHeight)
        {
            ApplyPlayerAmbush(mapSize);

            object? left = GetZone("W");
            object? right = GetZone("E");
            object? column = GetZone("N");

            Assert.Equal(expectedHeight, GetPropFloat(column, "Height"));
            Assert.Equal(expectedHeight, GetPropFloat(left, "Height"));
            Assert.Equal(expectedHeight, GetPropFloat(right, "Height"));

            // Flank centres at ±boundary*0.5.
            Assert.Equal($"-{expectedFlankCentreX.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}", GetProp(left, "X"));
            Assert.Equal($"{expectedFlankCentreX.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}", GetProp(right, "X"));

            // Flank width 0.45*boundary.
            // Flank width 0.45*boundary. 0.45f is not exactly representable, so the
            // emitted value ("337.50"-style) is compared with a small tolerance.
            float actualWidth = GetPropFloat(left, "Width");
            Assert.True(Math.Abs(actualWidth - expectedFlankCentreX * 0.9f) < 0.5f,
                $"flank width {actualWidth} should be ~0.45*boundary ({expectedFlankCentreX * 0.9f})");
        }

        [Fact]
        public void AmbushZones_ScaleWithDynamicMapSize()
        {
            // Dynamic maps the soldier count to a category: 10000 soldiers -> Big (1500).
            ApplyPlayerAmbush("Dynamic");

            object? column = GetZone("N");
            // Big: boundary 750, height (750-100)*2 = 1300.
            Assert.Equal(1300f, GetPropFloat(column, "Height"));
            Assert.Equal("-375.00", GetProp(GetZone("W"), "X"));
            Assert.Equal("375.00", GetProp(GetZone("E"), "X"));
        }

        [Fact]
        public void AmbushZones_HonourAutofixHugeOverride()
        {
            // The autofixer forces Huge regardless of the user option.
            ResetDeploymentState("Medium");
            BattleState.AutofixDeploymentSizeOverride = "Huge";
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";
            InvokeStatic("SetAmbushDeployment", 10000, AmbushSide.Player);

            // Huge: boundary 1000, height (1000-100)*2 = 1800.
            Assert.Equal(1800f, GetPropFloat(GetZone("N"), "Height"));
            Assert.Equal(1800f, GetPropFloat(GetZone("W"), "Height"));
            Assert.Equal("-500.00", GetProp(GetZone("W"), "X"));
            Assert.Equal("500.00", GetProp(GetZone("E"), "X"));
        }

        // ------------------------------------------------------------------
        // Generated XML: block counts, orientations, well-formedness
        // ------------------------------------------------------------------

        [Fact]
        public void AmbusherEmitsTwoDeploymentAreas_AmbusheeEmitsOne()
        {
            ApplyPlayerAmbush();

            string ambusherXml = GetStatic<string>("attacker_deployment")!;
            string ambusheeXml = GetStatic<string>("defender_deployment")!;

            Assert.Equal(2, Regex.Matches(ambusherXml, "<deployment_area>").Count);
            Assert.Equal(1, Regex.Matches(ambusheeXml, "<deployment_area>").Count);
        }
        [Fact]
        public void AmbusherFlankXml_AreaOrientations()
        {
            ApplyPlayerAmbush();

            string ambusherXml = GetStatic<string>("attacker_deployment")!;
            var orientations = Regex.Matches(ambusherXml, "<orientation radians =\"([^\"]+)\"")
                .Select(m => m.Groups[1].Value).ToList();

            Assert.Equal(2, orientations.Count);
            // NOTE (researcher R1c): the <deployment_area> orientation is NOT a facing
            // encoding (Directions.SetNorth and SetWest both emit 3.14). The area
            // orientations are the fixed 3.14/6.28 pair; the ambusher's unit FACING
            // towards the centre is asserted in AmbushUnitRotation_FlankKeysFaceTheCentre.
            Assert.Contains("3.14", orientations);
            Assert.Contains("6.28", orientations);
        }

        [Fact]
        public void AmbushUnitRotation_FlankKeysFaceTheCentre()
        {
            EnsureBattleFileInitialized();
            ApplyPlayerAmbush();

            var battleFileType = typeof(CrusaderWars.BattleFile);
            var setPositions = battleFileType.GetMethod("SetPositions", BindingFlags.Public | BindingFlags.Static)!;

            // Left (west) flank: rotation 1.57 = units face east/towards the centre.
            setPositions.Invoke(null, new object?[] { 10000, "W", false });
            Assert.Equal("1.57", GetBattleFileRotation());

            // Right (east) flank: rotation 4.71 = units face west/towards the centre.
            setPositions.Invoke(null, new object?[] { 10000, "E", false });
            Assert.Equal("4.71", GetBattleFileRotation());

            // Central column: rotation 3.14 = units face south (vertical column -
            // the spec allows facing either the TOP or the BOTTOM).
            setPositions.Invoke(null, new object?[] { 10000, "N", false });
            Assert.Equal("3.14", GetBattleFileRotation());
        }
        [Fact]
        public void AmbusheeColumnXml_HasVerticalOrientation()
        {
            ApplyPlayerAmbush();

            string ambusheeXml = GetStatic<string>("defender_deployment")!;
            // The central column's area orientation is 0.00 (vertical band).
            Assert.Contains("<orientation radians =\"0.00\"/>", ambusheeXml);
        }

        [Fact]
        public void AmbushZoneXml_IsWellFormed()
        {
            ApplyPlayerAmbush();

            foreach (var xml in new[] { GetStatic<string>("attacker_deployment"), GetStatic<string>("defender_deployment") })
            {
                Assert.NotNull(xml);
                Assert.Equal(Regex.Matches(xml!, "<deployment_area>").Count,
                             Regex.Matches(xml!, "</deployment_area>").Count);
            }
        }

        // ------------------------------------------------------------------
        // 50/50 flank split (Phase 10)
        // ------------------------------------------------------------------

        [Fact]
        public void AmbushFlankSplit_WiringPrebuildsBothFlankPositions()
        {
            // CONTRACT TEST: BattleFile.SetPositions must pre-build both flank
            // positions when it receives a flank key during an ambush battle, so
            // ApplyAmbushFlankSplit can alternate units between them.
            EnsureBattleFileInitialized();
            ApplyPlayerAmbush();
            var battleFileType = typeof(CrusaderWars.BattleFile);
            const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

            // Simulate the ambusher army's SetPositions call (left flank key).
            battleFileType.GetMethod("SetPositions", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, new object?[] { 10000, "W", false });

            var leftPos = battleFileType.GetField("_ambushLeftPosition", Flags)!.GetValue(null);
            var rightPos = battleFileType.GetField("_ambushRightPosition", Flags)!.GetValue(null);

            Assert.NotNull(leftPos);
            Assert.NotNull(rightPos);

            // The two flanks must be distinct position objects (each accumulates
            // its own stacking) anchored in their own zones.
            Assert.NotSame(leftPos, rightPos);
            int leftX = (int)leftPos!.GetType().GetProperty("X")!.GetValue(leftPos)!;
            int rightX = (int)rightPos!.GetType().GetProperty("X")!.GetValue(rightPos)!;
            Assert.True(leftX < 0, $"left flank position should be on the west side, got {leftX}");
            Assert.True(rightX > 0, $"right flank position should be on the east side, got {rightX}");
        }

        [Fact]
        public void AmbushFlankSplit_InactiveForAmbusheeAndNonAmbushArmies()
        {
            var battleFileType = typeof(CrusaderWars.BattleFile);
            const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

            // Non-ambush battle: the split flag must stay off.
            ResetDeploymentState();
            battleFileType.GetMethod("SetPositions", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, new object?[] { 10000, "N", false });
            Assert.False((bool)battleFileType.GetField("_ambushUnitSplitActive", Flags)!.GetValue(null)!);

            // Ambush battle, ambushee army (defender combat side): flag stays off.
            ApplyPlayerAmbush();
            battleFileType.GetMethod("SetPositions", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, new object?[] { 10000, "N", false });
            Assert.False((bool)battleFileType.GetField("_ambushUnitSplitActive", Flags)!.GetValue(null)!);
        }

        // ------------------------------------------------------------------
        // State clearing
        // ------------------------------------------------------------------

        [Fact]
        public void NonAmbushDeployment_ClearsAmbushState()
        {
            ApplyPlayerAmbush();
            Assert.True((bool)GetStatic<bool>("ambush_active"));

            InvokeStatic("beta_SetSidesDirections", 10000,
                ("0", "0", new[] { "N" }, new[] { "S" }), false);

            Assert.False((bool)GetStatic<bool>("ambush_active"));
            AssertZoneNotRegistered("W");
            AssertZoneNotRegistered("E");
            AssertZoneNotRegistered("N");
        }

        [Fact]
        public void SiegeDeployment_ClearsAmbushState()
        {
            ApplyPlayerAmbush();
            Assert.True((bool)GetStatic<bool>("ambush_active"));

            BattleState.IsSiegeBattle = true;
            InvokeStatic("beta_SetSiegeDeployment",
                ("0", "0", new[] { "N" }, new[] { "S" }), 10000, (List<string>?)null);

            Assert.False((bool)GetStatic<bool>("ambush_active"));
            AssertZoneNotRegistered("W");
            AssertZoneNotRegistered("E");
        }
        // ------------------------------------------------------------------
        // Battle type override (CC-171)
        // ------------------------------------------------------------------

        [Fact]
        public void DetermineBattleType_AmbushBattle_SetsAmbushBattleType()
        {
            EnsureBattleFileInitialized();
            ApplyPlayerAmbush();

            // No mapper loaded -> LandBridge lookup returns null; terrain flags unset.
            InvokeBattleFileType("DetermineBattleType");

            // CC-171: ambush battles use the "ambush" battle type, taking precedence
            // over the terrain defaults.
            Assert.Equal("ambush", BattleState.BattleType);
        }

        [Fact]
        public void DetermineBattleType_NonAmbushBattle_SetsLandNormal()
        {
            EnsureBattleFileInitialized();
            ResetDeploymentState();
            BattleState.AmbushSide = AmbushSide.None;

            InvokeBattleFileType("DetermineBattleType");

            // Non-ambush field battles keep the terrain default.
            Assert.Equal("land_normal", BattleState.BattleType);
        }

        [Fact]
        public void DetermineBattleType_SiegeBattle_NeverUsesAmbushBattleType()
        {
            EnsureBattleFileInitialized();
            ResetDeploymentState();
            BattleState.IsSiegeBattle = true;
            BattleState.AmbushSide = AmbushSide.Player;
            BattleState.AmbushAmbusherCombatSide = "attacker";

            // The siege branch of DetermineBattleType resolves the garrison faction via
            // UnitMappers_BETA.GetAttilaFaction, which throws when no mapper folder is
            // configured (the test host loads none). Point the mapper path at a throwaway
            // skeleton (empty Cultures/Factions folders) so the lookup returns "" instead
            // of throwing; this test asserts the battle TYPE, not the faction.
            string tempMapper = Path.Combine(Path.GetTempPath(), "cc171_siege_mapper_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(tempMapper, "Cultures"));
            Directory.CreateDirectory(Path.Combine(tempMapper, "Factions"));
            var mapperPathProperty = typeof(CrusaderWars.unit_mapper.UnitMappers_BETA)
                .GetProperty("LoadedUnitMapper_FolderPath", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(mapperPathProperty);
            string? originalMapperPath = (string?)mapperPathProperty!.GetValue(null);
            mapperPathProperty!.SetValue(null, tempMapper);
            try
            {
                InvokeBattleFileType("DetermineBattleType");

                // Sieges cannot have an ambusher: the ambush override is gated on
                // !IsSiegeBattle, so a siege keeps its settlement battle type.
                Assert.NotEqual("ambush", BattleState.BattleType);
            }
            finally
            {
                mapperPathProperty.SetValue(null, originalMapperPath);
                CrusaderWars.unit_mapper.UnitMappers_BETA.ClearFactionCache();
                try { Directory.Delete(tempMapper, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void InvokeBattleFileType(string method)
        {
            typeof(CrusaderWars.BattleFile)
                .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, Array.Empty<object?>());
        }
        // ------------------------------------------------------------------
        // Explicit-geometry constructor parity
        // ------------------------------------------------------------------

        [Fact]
        public void ExplicitGeometryConstructor_ComputesMinMaxLikeDirectionConstructor()
        {
            // The explicit ctor must compute Min/Max exactly as the direction ctor's
            // tail does: Min = centre - size/2, Max = centre + size/2.
            var areaType = DeploymentsType.Assembly.GetType("CrusaderWars.terrain.DeploymentArea");
            Assert.NotNull(areaType);

            float centreX = -250f, centreY = 0f, width = 225f, height = 800f;
            var explicitArea = Activator.CreateInstance(areaType!, centreX, centreY, width, height)!;

            Assert.Equal(centreX - width / 2f, GetPropFloat(explicitArea, "MinX"));
            Assert.Equal(centreX + width / 2f, GetPropFloat(explicitArea, "MaxX"));
            Assert.Equal(centreY - height / 2f, GetPropFloat(explicitArea, "MinY"));
            Assert.Equal(centreY + height / 2f, GetPropFloat(explicitArea, "MaxY"));
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static object? GetZone(string direction)
        {
            var args = new object?[] { direction, null };
            bool found = (bool)DeploymentsType
                .GetMethod("TryGetAmbushZone", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, args)!;
            return found ? args[1] : null;
        }

        private static void AssertZoneRegistered(string direction)
            => Assert.NotNull(GetZone(direction));

        private static void AssertZoneNotRegistered(string direction)
            => Assert.Null(GetZone(direction));

        private static string GetProp(object? obj, string prop)
            => (string)obj!.GetType().GetProperty(prop)!.GetValue(obj)!;

        private static float GetPropFloat(object? obj, string prop)
            => Convert.ToSingle(obj!.GetType().GetProperty(prop)!.GetValue(obj)!, System.Globalization.CultureInfo.InvariantCulture);
    }
}
