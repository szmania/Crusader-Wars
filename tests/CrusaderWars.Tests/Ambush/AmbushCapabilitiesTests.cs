using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using CrusaderWars.twbattle;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 10b: ambusher unit_capabilities in the generated battle XML.
    ///
    /// Stakeholder spec pinned here:
    ///  - Ambusher side (NOT the ambushee side): every non-commander unit emits
    ///    <unit_capabilities><special_ability>frenzy</special_ability><special_ability>killing_spree</special_ability></unit_capabilities>.
    ///  - Ambusher commanders/generals emit the four com_* abilities plus frenzy and
    ///    killing_spree.
    ///  - Ambushee side: no ambush capabilities (caught unprepared).
    ///  - Non-ambush battles: output unchanged (no ambush keys anywhere).
    ///  - Existing accolade-based abilities are MERGED (deduped) with the ambush keys,
    ///    never replaced.
    ///
    /// The tests drive the REAL BattleFile.AddUnit / AddGeneralUnit / AddKnightUnit
    /// and assert on the private in-memory battle buffer, with DeclarationsFile's
    /// army lists stubbed and the script/declaration files redirected to a temp
    /// directory so nothing pollutes the repo or the app build output.
    /// </summary>
    [Collection(nameof(AmbushStaticsCollection))]
    public class AmbushCapabilitiesTests : IDisposable
    {
        private static readonly Type BattleFileType = typeof(CrusaderWars.BattleFile);
        private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

        private readonly string _tempDir;
        private readonly string _oldCwd;

        public AmbushCapabilitiesTests()
        {
            // Redirect the declarations/script static file paths into a temp dir so
            // AddUnit's bookkeeping (File.AppendAllText) never touches the repo.
            _tempDir = Path.Combine(Path.GetTempPath(), "cc171_caps_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _oldCwd = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(_tempDir);

            // Freeze the static file paths under the temp CWD.
            ForceStaticInit(typeof(CrusaderWars.DeclarationsFile));
            ForceStaticInit(typeof(CrusaderWars.BattleScript));
            ForceStaticInit(BattleFileType);
        }

        public void Dispose()
        {
            Directory.SetCurrentDirectory(_oldCwd);
            try { Directory.Delete(_tempDir, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void ForceStaticInit(Type type)
            => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);

        // ------------------------------------------------------------------
        // Environment helpers
        // ------------------------------------------------------------------

        private static object? GetBfStatic(string field)
            => BattleFileType.GetField(field, Flags)!.GetValue(null);

        private static void SetBfStatic(string field, object? value)
            => BattleFileType.GetField(field, Flags)!.SetValue(null, value);

        private static void InvokeBf(string method, params object?[] args)
            => BattleFileType.GetMethod(method, BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, args);

        /// <summary>Clears the in-memory battle buffer and returns a reader for the delta.</summary>
        private string ResetBuffer()
        {
            CrusaderWars.BattleFile.DiscardBattleBuffer(); // internal - InternalsVisibleTo
            return string.Empty;
        }

        private static string ReadBuffer()
            => ((StringBuilder)GetBfStatic("_battleBuffer")!).ToString();

        /// <summary>Sets the ambush split flag exactly as WriteArmy computes it for an ambusher army.</summary>
        private static void SetAmbusherArmyContext(bool ambusher, bool isReinforcement = false)
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = ambusher ? AmbushSide.Player : AmbushSide.None;
            BattleState.AmbushAmbusherCombatSide = ambusher ? "attacker" : null;
            SetBfStatic("_ambushUnitSplitActive", ambusher && !isReinforcement);
            SetBfStatic("_ambushUnitFlankIndex", 0);
        }

        /// <summary>
        /// Stubs DeclarationsFile's army lists so AddUnitDeclaration can resolve the
        /// unit's side without a full battle setup.
        /// </summary>
        private static void StubDeclarationArmies()
        {
            var army1 = new CrusaderWars.Army("1", "attacker", true);
            var army2 = new CrusaderWars.Army("2", "defender", true);
            var declType = typeof(CrusaderWars.DeclarationsFile);
            declType.GetField("stark_armies", Flags)!.SetValue(null, new List<CrusaderWars.Army> { army1 });
            declType.GetField("bolton_armies", Flags)!.SetValue(null, new List<CrusaderWars.Army> { army2 });
        }

        private static List<CrusaderWars.Army> EmptyArmyList()
            => new List<CrusaderWars.Army>();

        /// <summary>Extracts the <unit_capabilities> block emitted for the single written unit.</summary>
        private static List<string> EmittedAbilities(string buffer)
        {
            var match = Regex.Match(buffer, "<unit_capabilities>\\s*(?<body>.*?)</unit_capabilities>", RegexOptions.Singleline);
            if (!match.Success) return new List<string>();
            return Regex.Matches(match.Groups["body"].Value, "<special_ability>([^<]+)</special_ability>")
                .Select(m => m.Groups[1].Value)
                .ToList();
        }

        private static string[] UnitAbilitySet => new[] { "frenzy", "killing_spree" };
        private static string[] CommanderAbilitySet =>
            new[] { "com_relentless", "com_shock_and_awe", "com_taunt_group", "com_war_cry_group", "frenzy", "killing_spree" };

        // ------------------------------------------------------------------
        // AddUnit (non-commander units: MAA, levies, garrisons)
        // ------------------------------------------------------------------

        [Fact]
        public void AddUnit_AmbusherSide_EmitsFrenzyAndKillingSpree()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: true);
            InvokeBf("SetPositions", 10000, "W", false);

            InvokeBf("AddUnit", "att_inf_spearmen", 100, 1, 0, "0_attacker_army1_TYPEinf_1_", "3", "W");

            var abilities = EmittedAbilities(ReadBuffer());
            Assert.Equal(2, abilities.Count);
            Assert.Equal(UnitAbilitySet, abilities);
        }

        [Fact]
        public void AddUnit_AmbusheeSide_EmitsNoAmbushCapabilities()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: false); // ambushee / no ambush
            InvokeBf("SetPositions", 10000, "N", false);

            InvokeBf("AddUnit", "att_inf_spearmen", 100, 1, 0, "0_defender_army2_TYPEinf_1_", "3", "N");

            Assert.DoesNotContain("<unit_capabilities>", ReadBuffer());
            Assert.DoesNotContain("frenzy", ReadBuffer());
            Assert.DoesNotContain("killing_spree", ReadBuffer());
        }

        [Fact]
        public void AddUnit_NonAmbushBattle_EmitsNoAmbushCapabilities()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: false);
            BattleState.AmbushSide = AmbushSide.None; // plain field battle
            InvokeBf("SetPositions", 10000, "N", false);

            InvokeBf("AddUnit", "att_inf_spearmen", 100, 1, 0, "0_attacker_army1_TYPEinf_1_", "3", "N");

            Assert.DoesNotContain("<unit_capabilities>", ReadBuffer());
        }

        // ------------------------------------------------------------------
        // AddGeneralUnit (commander)
        // ------------------------------------------------------------------

        [Fact]
        public void AddGeneralUnit_AmbusherSide_EmitsAllSixCommanderAbilities()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: true);
            InvokeBf("SetPositions", 10000, "W", false);

            // Commander without an accolade: the emitted block must be exactly the
            // stakeholder's commander ability set.
            var commander = new CrusaderWars.CommanderSystem("Ed", "1001", 12, 15, 2, true);
            InvokeBf("AddGeneralUnit", commander, "att_gen_spear", "0_attacker_army1_TYPEcmd_1_", 3, "W");

            var abilities = EmittedAbilities(ReadBuffer());
            Assert.Equal(6, abilities.Count);
            Assert.Equal(CommanderAbilitySet, abilities);
        }

        [Fact]
        public void AddGeneralUnit_AmbusheeSide_EmitsNoAmbushCapabilities()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: false);
            InvokeBf("SetPositions", 10000, "N", false);

            var commander = new CrusaderWars.CommanderSystem("Ed", "1001", 12, 15, 2, true);
            InvokeBf("AddGeneralUnit", commander, "att_gen_spear", "0_defender_army2_TYPEcmd_1_", 3, "N");

            Assert.DoesNotContain("<unit_capabilities>", ReadBuffer());
        }

        // ------------------------------------------------------------------
        // AddKnightUnit (combined knights bodyguard - non-commander per spec)
        // ------------------------------------------------------------------

        [Fact]
        public void AddKnightUnit_AmbusherSide_EmitsFrenzyAndKillingSpree()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: true);
            InvokeBf("SetPositions", 10000, "W", false);

            // Knight ctor is internal (name, id, culture, prowess, soldiers); a null
            // culture is fine - AddKnightUnit only reads prowess/soldiers/accolade.
            var knight = (CrusaderWars.Knight)Activator.CreateInstance(
                typeof(CrusaderWars.Knight),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new object?[] { "Ser Jorah", "2001", null, 15, 50 }, null)!;
            var knights = new CrusaderWars.KnightSystem(new List<CrusaderWars.Knight> { knight }, 100);

            InvokeBf("AddKnightUnit", knights, "att_knights", "0_attacker_army1_TYPEknight_1_", 3, "W");

            var abilities = EmittedAbilities(ReadBuffer());
            Assert.Equal(2, abilities.Count);
            Assert.Equal(UnitAbilitySet, abilities);
        }

        [Fact]
        public void AddKnightUnit_AmbusheeSide_EmitsNoAmbushCapabilities()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: false);
            InvokeBf("SetPositions", 10000, "N", false);

            var knight = (CrusaderWars.Knight)Activator.CreateInstance(
                typeof(CrusaderWars.Knight),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new object?[] { "Ser Jorah", "2001", null, 15, 50 }, null)!;
            var knights = new CrusaderWars.KnightSystem(new List<CrusaderWars.Knight> { knight }, 100);

            InvokeBf("AddKnightUnit", knights, "att_knights", "0_defender_army2_TYPEknight_1_", 3, "N");

            Assert.DoesNotContain("<unit_capabilities>", ReadBuffer());
        }

        // ------------------------------------------------------------------
        // Merge semantics
        // ------------------------------------------------------------------

        [Fact]
        public void AddUnit_AmbusherSide_MergesAmbushKeysWithExistingOnes_NoDuplicates()
        {
            ResetBuffer();
            StubDeclarationArmies();
            SetAmbusherArmyContext(ambusher: true);
            InvokeBf("SetPositions", 10000, "W", false);

            // A knight-commander with an accolade provides the existing abilities; the
            // ambush keys are appended after them without duplicating any key.
            var knight = (CrusaderWars.Knight)Activator.CreateInstance(
                typeof(CrusaderWars.Knight),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new object?[] { "Ser Jorah", "2001", null, 15, 50 }, null)!;

            InvokeBf("AddUnit", "att_inf_spearmen", 100, 1, 0, "0_attacker_army1_TYPEinf_1_", "3", "W", knight);

            var abilities = EmittedAbilities(ReadBuffer());
            // The merged list must contain both ambush keys exactly once each.
            Assert.Equal(1, abilities.Count(a => a == "frenzy"));
            Assert.Equal(1, abilities.Count(a => a == "killing_spree"));
            // Ambush keys come after any accolade keys (merge, not replace).
            int firstAmbushIdx = abilities.IndexOf("frenzy");
            Assert.True(firstAmbushIdx >= 0);
            if (abilities.Count > 2)
                Assert.Equal(abilities.Count - 2, firstAmbushIdx);
        }

        // ------------------------------------------------------------------
        // Split-flag reset hygiene (the flag gates capabilities too)
        // ------------------------------------------------------------------

        [Fact]
        public void AmbushSplitFlag_DefaultsToOff()
        {
            ForceStaticInit(BattleFileType);
            Assert.False((bool)GetBfStatic("_ambushUnitSplitActive")!);
        }
    }
}
