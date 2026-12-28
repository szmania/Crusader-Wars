using System.Reflection;
using System.Text;
using CrusaderWars.twbattle;
using CrusaderWars.unit_mapper;
using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: 50/50 night-ambush chance (contract: .cecli/workspace/research/cc171_night_ambush.md).
    ///
    /// Spec pinned here:
    ///  - Ambush battles get a 50/50 chance to be fought at night, but ONLY when the active
    ///    unit mapper's Weather XML defines Night environments; otherwise day fallback.
    ///  - Non-ambush battles and sieges are ALWAYS day (byte-identical output).
    ///  - The decision is resolved once per battle-file generation (idempotent); autofix
    ///    re-runs reset it via BETA_CreateBattle and re-roll.
    ///  - When night wins, time_of_day = "night" and the weather block's environment_key
    ///    is replaced by the chosen mapper Night environment key.
    ///
    /// BattleFile members are driven via reflection so the tests are robust to the
    /// internal/private visibility of the night-ambush statics. WeatherData is exercised
    /// through its public API against temp mapper folders.
    /// </summary>
    [Collection(nameof(AmbushStaticsCollection))]
    public class AmbushNightTests : IDisposable
    {
        private static readonly Type BattleFileType = typeof(CrusaderWars.BattleFile);
        private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

        private readonly string _tempDir;
        private readonly string _oldCwd;

        public AmbushNightTests()
        {
            // Same proven pattern as AmbushCapabilitiesTests: redirect CWD into a temp dir
            // and freeze BattleFile's static paths so nothing pollutes the repo.
            _tempDir = Path.Combine(Path.GetTempPath(), "cc171_night_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _oldCwd = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(_tempDir);
            ForceStaticInit(BattleFileType);
        }

        public void Dispose()
        {
            Directory.SetCurrentDirectory(_oldCwd);
            ResetNightState();
            BattleState.ClearBattleState();
            try { Directory.Delete(_tempDir, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static void ForceStaticInit(Type type)
            => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);

        private static object? GetBfStatic(string field)
            => BattleFileType.GetField(field, Flags)!.GetValue(null);

        private static void SetBfStatic(string field, object? value)
            => BattleFileType.GetField(field, Flags)!.SetValue(null, value);

        private static void ResetNightState()
        {
            SetBfStatic("_ambushNightResolved", false);
            SetBfStatic("_ambushNightEnvironmentKey", null);
        }

        private static string? NightKey => (string?)GetBfStatic("_ambushNightEnvironmentKey");

        private static bool NightResolved => (bool)GetBfStatic("_ambushNightResolved")!;

        private static void InvokeResolveAmbushNight()
            => BattleFileType.GetMethod("ResolveAmbushNight", Flags)!.Invoke(null, null);

        private static string ReadBuffer()
            => ((StringBuilder)BattleFileType.GetField("_battleBuffer", Flags)!.GetValue(null)!).ToString();

        /// <summary>
        /// SetBattleDescription has two overloads ((Army?, int) and (string, int));
        /// GetMethod(name) would throw AmbiguousMatchException, so disambiguate by
        /// the first parameter's type.
        /// </summary>
        private static void InvokeSetBattleDescription(string combatSide, int totalSoldiers)
        {
            var method = BattleFileType.GetMethods(Flags)
                .Single(m => m.Name == "SetBattleDescription"
                             && m.GetParameters()[0].ParameterType == typeof(string));
            method.Invoke(null, new object?[] { combatSide, totalSoldiers });
        }

        private static void InvokeSetBattleTerrain(string x, string y, string weatherKey, string gameMap)
            => BattleFileType.GetMethod("SetBattleTerrain", Flags)!
                .Invoke(null, new object?[] { x, y, weatherKey, gameMap });

        /// <summary>Seeds the ModOptions keys SetBattleDescription reads (TimeLimit, map size).</summary>
        private static void SeedModOptions()
        {
            var opts = CrusaderWars.client.ModOptions.optionsValuesCollection;
            opts["TimeLimit"] = "Enabled";
            opts["BattleMapsSize"] = "Medium";
        }

        private static void SetupAmbushBattle()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            BattleState.AmbushSide = AmbushSide.Player;
        }

        /// <summary>Writes a temp mapper folder, optionally containing a Weather XML file.</summary>
        private static string WriteMapper(string? weatherXml)
        {
            string mapper = Path.Combine(Path.GetTempPath(), "cc171_mapper_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(mapper);
            if (weatherXml != null)
            {
                Directory.CreateDirectory(Path.Combine(mapper, "Weather"));
                File.WriteAllText(Path.Combine(mapper, "Weather", "weather.xml"), weatherXml);
            }
            return mapper;
        }

        private const string DayOnlyXml =
            "<Weather><Land><Day>" +
            "<WeatherType ck3_type=\"summer\"><Environment key=\"Weather\\X\\day.environment\"/></WeatherType>" +
            "</Day></Land></Weather>";

        private const string DayAndNightXml =
            "<Weather><Land><Day>" +
            "<WeatherType ck3_type=\"summer\"><Environment key=\"Weather\\X\\day.environment\"/></WeatherType>" +
            "</Day>" +
            "<Night>" +
            "<WeatherType ck3_type=\"summer\"><Environment key=\"Weather\\X\\night.environment\"/></WeatherType>" +
            "<WeatherType ck3_type=\"winter\"><Environment key=\"Weather\\Y\\night.environment\"/></WeatherType>" +
            "</Night></Land></Weather>";

        // ------------------------------------------------------------------
        // WeatherData Night parsing (public API, temp mapper folders)
        // ------------------------------------------------------------------

        [Fact]
        public void LoadFromMapper_NightEnvironments_AreParsed()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayAndNightXml));

            Assert.True(WeatherData.Instance.HasNightEnvironments());
            var nights = WeatherData.Instance.GetAllNightEnvironments();
            Assert.Equal(2, nights.Count);
            Assert.Contains(nights, e => e.Key == "Weather\\X\\night.environment" && e.Ck3Type == "summer");
            Assert.Contains(nights, e => e.Key == "Weather\\Y\\night.environment" && e.Ck3Type == "winter");
        }

        [Fact]
        public void LoadFromMapper_DayOnly_NoNightEnvironments()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayOnlyXml));

            Assert.False(WeatherData.Instance.HasNightEnvironments());
            Assert.Empty(WeatherData.Instance.GetAllNightEnvironments());
        }

        [Fact]
        public void LoadFromMapper_NoWeatherFolder_NoNightEnvironments()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(null));

            Assert.False(WeatherData.Instance.HasNightEnvironments());
            Assert.Empty(WeatherData.Instance.GetAllNightEnvironments());
        }

        [Fact]
        public void LoadFromMapper_ClearsStaleNightEnvironments()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayAndNightXml));
            Assert.True(WeatherData.Instance.HasNightEnvironments());

            // Re-load with a mapper that ships no Night definitions: the .Clear() contract.
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayOnlyXml));

            Assert.False(WeatherData.Instance.HasNightEnvironments());
            Assert.Empty(WeatherData.Instance.GetAllNightEnvironments());
        }

        // ------------------------------------------------------------------
        // ResolveAmbushNight contract (reflection; BattleFile statics)
        // ------------------------------------------------------------------

        [Fact]
        public void ResolveAmbushNight_NonAmbush_KeepsDayKey()
        {
            // Night environments EXIST - the gate must be the ambush check, not the env check.
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayAndNightXml));
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            ResetNightState();

            InvokeResolveAmbushNight();

            Assert.Null(NightKey);
            Assert.True(NightResolved); // decision is made (day), just not night
        }

        [Fact]
        public void ResolveAmbushNight_Siege_KeepsDayKey()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayAndNightXml));
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = true;
            BattleState.AmbushSide = AmbushSide.Player;
            ResetNightState();

            InvokeResolveAmbushNight();

            Assert.Null(NightKey);
        }

        [Fact]
        public void ResolveAmbushNight_AmbushWithoutNightEnvironments_KeepsDayKey()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayOnlyXml));
            SetupAmbushBattle();

            // Roll outcome is random; with no Night environments the key must stay null
            // on EVERY iteration regardless of the roll.
            for (int i = 0; i < 30; i++)
            {
                ResetNightState();
                InvokeResolveAmbushNight();
                Assert.Null(NightKey);
            }
        }

        [Fact]
        public void ResolveAmbushNight_AmbushWithNightEnvironments_PicksMapperKeyOrDay()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayAndNightXml));
            SetupAmbushBattle();
            var mapperNightKeys = WeatherData.Instance.GetAllNightEnvironments().Select(e => e.Key).ToHashSet();

            bool sawNight = false;
            bool sawDay = false;
            for (int i = 0; i < 100; i++)
            {
                ResetNightState();
                InvokeResolveAmbushNight();

                if (NightKey == null) sawDay = true;
                else
                {
                    Assert.Contains(NightKey, mapperNightKeys); // never a foreign key
                    sawNight = true;
                }
            }

            // Statistical 50/50 sanity: with 100 fresh rolls both buckets must occur
            // (P(all one outcome) = 2^-100, effectively impossible).
            Assert.True(sawDay, "Expected at least one day outcome over 100 rolls.");
            Assert.True(sawNight, "Expected at least one night outcome over 100 rolls.");
        }

        [Fact]
        public void ResolveAmbushNight_IsIdempotent()
        {
            WeatherData.Instance.LoadFromMapper(WriteMapper(DayAndNightXml));
            SetupAmbushBattle();
            ResetNightState();

            InvokeResolveAmbushNight();
            var keyAfterFirst = NightKey;

            InvokeResolveAmbushNight();
            InvokeResolveAmbushNight();

            Assert.True(NightResolved);
            Assert.Equal(keyAfterFirst, NightKey); // repeated calls never change the outcome
        }

        // ------------------------------------------------------------------
        // XML emission (SetBattleDescription / SetBattleTerrain)
        // ------------------------------------------------------------------

        [Fact]
        public void SetBattleDescription_ForcedNightKey_EmitsNightTimeOfDay()
        {
            SeedModOptions();
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            SetBfStatic("_ambushNightResolved", true); // freeze the decision so any internal resolve is a no-op
            SetBfStatic("_ambushNightEnvironmentKey", "Weather\\X\\night.environment");
            CrusaderWars.BattleFile.DiscardBattleBuffer();

            InvokeSetBattleDescription("1", 1000);

            Assert.Contains("<time_of_day>night</time_of_day>", ReadBuffer());
        }

        [Fact]
        public void SetBattleDescription_ForcedNullKey_EmitsDayTimeOfDay()
        {
            SeedModOptions();
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            SetBfStatic("_ambushNightResolved", true);
            SetBfStatic("_ambushNightEnvironmentKey", null);
            CrusaderWars.BattleFile.DiscardBattleBuffer();

            InvokeSetBattleDescription("1", 1000);

            Assert.Contains("<time_of_day>day</time_of_day>", ReadBuffer());
            Assert.DoesNotContain("<time_of_day>night</time_of_day>", ReadBuffer());
        }

        [Fact]
        public void SetBattleTerrain_ForcedNightKey_OverridesEnvironmentKey()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            SetBfStatic("_ambushNightEnvironmentKey", "Weather\\X\\night.environment");
            CrusaderWars.BattleFile.DiscardBattleBuffer();

            InvokeSetBattleTerrain("10", "20", "Weather\\DAY\\day.environment", "Terrain/battles/main_attila_map/");

            string buffer = ReadBuffer();
            Assert.Contains("<environment_key>Weather\\X\\night.environment</environment_key>", buffer);
            Assert.DoesNotContain("Weather\\DAY\\day.environment", buffer); // passed-in day key replaced
        }

        [Fact]
        public void SetBattleTerrain_NullKey_KeepsPassedWeatherKey()
        {
            BattleState.ClearBattleState();
            BattleState.IsSiegeBattle = false;
            SetBfStatic("_ambushNightEnvironmentKey", null);
            CrusaderWars.BattleFile.DiscardBattleBuffer();

            InvokeSetBattleTerrain("10", "20", "Weather\\DAY\\day.environment", "Terrain/battles/main_attila_map/");

            Assert.Contains("<environment_key>Weather\\DAY\\day.environment</environment_key>", ReadBuffer());
        }
    }
}
