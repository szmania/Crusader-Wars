using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Linq;
using CrusaderWars.client;
using CrusaderWars.client.Options;

namespace CrusaderWars.Tests;

/// <summary>
/// CC-328 runtime localization suite. Complements LocalizationStringsTests (static resx
/// analysis) with checks that exercise LocalizationService itself plus reflection and
/// source-scan gates:
///   1. the 11-language registry is complete and every FlagResource resolves to a real Bitmap,
///   2. SetLanguage round-trips all 11 codes and persists CurrentCulture,
///   3. GetString falls back to the raw key on a miss and formats {0} placeholders,
///   4. no culture .resx still carries English placeholder VALUES (P0 regression gate) —
///      the only allowed identical-to-English keys are brand names / same-word coincidences,
///   5. all 11 resx files are XML-valid with no duplicate keys,
///   6. every form that must live-switch implements ILocalizableForm with a public
///      ApplyLocalization(),
///   7. no hardcoded user-visible string literals remain in CrusaderWars/** UI code
///      (P1/P2 gate; fails while software_engineer's conversion is in progress).
/// All LocalizationService-mutating tests live in this single class so xUnit runs them
/// sequentially (one class = one collection) and static culture state cannot race.
/// </summary>
public class LocalizationRuntimeTests
{
    private static readonly string[] Cultures =
        { "de", "es", "fr", "ja", "ko", "pl", "pt", "ru", "tr", "zh-CN" };

    // Keys whose value is legitimately identical to English in at least one culture:
    // brand/product names (identical in all 10) plus same-word-in-target-language
    // coincidences measured on 2026-12-14 (e.g. "OK", "Error" in es, "Information" in de).
    // Anything outside this set that still equals the English value is an untranslated
    // placeholder and fails the gate.
    private static readonly HashSet<string> BrandOrCoincidenceKeys = new(StringComparer.Ordinal)
    {
        // brand names identical in all 10 cultures, plus per-culture same-word coincidences
        "AGOT", "AppTitle", "Attila", "CK3", "CrusaderKings", "Discord", "Lotr",
        "RealmsInExile", "Rome2", "Steam", "TWAttila", "TWRome2", "TheFallenEagle",
        // per-culture same-word coincidences (verified one by one — see below)
        // Brand names and UI-title words identical across/in languages: UM_AppTitle is the product name
        // (same brand as AppTitle), and UM_OptionsTitle = "Options" is identical in fr (same word in French).
        "UM_AppTitle", "UM_OptionsTitle",
        // UM_ColStatus = "Status" (de/pl), added with the SubmodSelectionForm / TWGameSelection /
        // UC_UnitMapper key sets on 2026-12-14 — verified coincidences, not untranslated placeholders.
        "SS_OK", "UM_ColStatus",
        "Information", "InformationTitle", "OK", "Playthrough", "Playthroughs", "Status",
        "TWProcessName", "ApplicationError", "Error", "ErrorTitle", "General", "Medieval",
        "No", "TotalPercent", "Image", "Question", "UR_Instructions",
    };

    // (relative path, literal) pairs that are intentionally NOT localized:
    // runtime-overwritten placeholders and a designer type-name artifact.
    private static readonly HashSet<(string Path, string Value)> HardcodedAllowlist =
        new()
        {
            ("CrusaderWars/client/LoadingScreen.Designer.cs", "Early Medieval 867 - 1150"), // overwritten per-playthrough by ChangeUnitMapperMessage
            ("CrusaderWars/client/BETAUPDATE_Message.Designer.cs", "*insert warning text*"),  // overwritten at runtime (Text_Warning.Text = message)
            ("CrusaderWars/client/BETAUPDATE_Message.Designer.cs", "WarningMessage"),        // designer Form.Text type-name artifact, never rendered
            ("CrusaderWars/client/WarningMessage/WarningMessage.Designer.cs", "*insert warning text*"), // overwritten at runtime
            ("CrusaderWars/client/WarningMessage/WarningMessage.Designer.cs", "WarningMessage"), // designer Form.Text type-name artifact, never rendered
            ("CrusaderWars/client/Options/Options.Designer.cs", "System.Drawing.Bitmap"),       // designer NullValue type-name artifact, not rendered text
        };

    private static int _initialized;

    private static void EnsureInitialized()
    {
        if (Interlocked.Exchange(ref _initialized, 1) == 0)
        {
            LocalizationService.Initialize();
            // LocalizationService.Initialize() binds its ResourceManager with
            // Assembly.GetExecutingAssembly(), which inside the xUnit host is the TEST
            // assembly — GetString would then miss every key and return the raw key name.
            // Rebind it to the application assembly so runtime behavior matches production.
            var appAssembly = typeof(CrusaderWars.HomePage).Assembly;
            var rmField = typeof(LocalizationService).GetField("_resourceManager",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(rmField);
            rmField!.SetValue(null, new ResourceManager("CrusaderWars.client.Strings", appAssembly));
        }
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CrusaderWars", "client", "Strings.resx")))
                return dir.FullName;
        }
        throw new DirectoryNotFoundException(
            $"Repo root not found (no CrusaderWars/client/Strings.resx above {AppContext.BaseDirectory}).");
    }

    private static string BaseResxPath() =>
        Path.Combine(RepoRoot(), "CrusaderWars", "client", "Strings.resx");

    private static string CultureResxPath(string culture) =>
        Path.Combine(RepoRoot(), "CrusaderWars", "client", $"Strings.{culture}.resx");

    private static Dictionary<string, string> LoadResx(string path)
    {
        var doc = XDocument.Load(path);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in doc.Root!.Elements("data"))
        {
            var name = e.Attribute("name")?.Value;
            var value = e.Element("value")?.Value;
            if (name != null && value != null)
                result[name] = value;
        }
        return result;
    }

    // ---------- 1. language registry + flag resources ----------

    [Fact]
    public void SupportedLanguages_HasExactly11Entries_EachWithFlagResource()
    {
        Assert.Equal(11, LocalizationService.SupportedLanguages.Count);
        string[] expected = { "en", "fr", "de", "ja", "ko", "pl", "ru", "zh-CN", "es", "pt", "tr" };
        foreach (var code in expected)
        {
            Assert.True(LocalizationService.SupportedLanguages.ContainsKey(code), $"missing language {code}");
            Assert.False(string.IsNullOrEmpty(LocalizationService.SupportedLanguages[code].FlagResource));
            Assert.False(string.IsNullOrEmpty(LocalizationService.SupportedLanguages[code].NativeName));
        }
    }

    [Fact]
    public void EveryFlagResource_ResolvesToNonEmptyBitmap_InPropertiesResources()
    {
        var resType = typeof(CrusaderWars.HomePage).Assembly.GetType("CrusaderWars.Properties.Resources");
        Assert.NotNull(resType);
        foreach (var kv in LocalizationService.SupportedLanguages)
        {
            var prop = resType!.GetProperty(kv.Value.FlagResource,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Assert.True(prop != null, $"Properties.Resources has no '{kv.Value.FlagResource}' (language {kv.Key})");
            var bmp = prop!.GetValue(null) as System.Drawing.Bitmap;
            Assert.NotNull(bmp);
            Assert.True(bmp!.Width > 0 && bmp.Height > 0, $"flag {kv.Value.FlagResource} is empty");
        }
    }

    // ---------- 2/3. SetLanguage + GetString behavior ----------

    [Fact]
    public void SetLanguage_RoundTrips_All11SupportedCodes()
    {
        EnsureInitialized();
        foreach (var code in LocalizationService.SupportedLanguages.Keys)
        {
            Assert.True(LocalizationService.SetLanguage(code), $"SetLanguage({code}) returned false");
            Assert.Equal(code, LocalizationService.CurrentCulture.Name);
        }
        Assert.True(LocalizationService.SetLanguage("en"));
        Assert.Equal("en", LocalizationService.CurrentCulture.Name);
    }

    [Fact]
    public void SetLanguage_RejectsUnknownCode_AndKeepsCurrentCulture()
    {
        EnsureInitialized();
        LocalizationService.SetLanguage("en");
        Assert.False(LocalizationService.SetLanguage("xx-NOPE"));
        Assert.Equal("en", LocalizationService.CurrentCulture.Name);
    }

    [Fact]
    public void GetString_UnknownKey_ReturnsTheKeyItself()
    {
        EnsureInitialized();
        LocalizationService.SetLanguage("en");
        Assert.Equal("NoSuchKey_XYZ_123", LocalizationService.GetString("NoSuchKey_XYZ_123"));
    }

    [Fact]
    public void GetString_WithArgs_FormatsPlaceholders_AndLeavesNoBraces()
    {
        EnsureInitialized();
        LocalizationService.SetLanguage("en");
        string result = LocalizationService.GetString("TotalPercent", 42);
        Assert.Contains("42", result);
        Assert.DoesNotContain("{0}", result);
    }

    [Fact]
    public void GetString_KnownKey_IsTranslated_InEveryCulture_NotRawKey()
    {
        EnsureInitialized();
        // "ReadyToStart" is translated in all 10 non-English cultures (P0 verified);
        // a missing culture value would fall back to the raw key name.
        foreach (var code in LocalizationService.SupportedLanguages.Keys)
        {
            LocalizationService.SetLanguage(code);
            string value = LocalizationService.GetString("ReadyToStart");
            Assert.NotEqual("ReadyToStart", value);
            Assert.False(string.IsNullOrWhiteSpace(value));
        }
        LocalizationService.SetLanguage("en");
    }

    // ---------- 4. P0 regression gate: no English placeholder VALUES remain ----------

    [Fact]
    public void CultureValues_AreNotEnglishPlaceholders_OutsideBrandAllowlist()
    {
        var baseVals = LoadResx(BaseResxPath());
        var problems = new List<string>();
        foreach (var culture in Cultures)
        {
            var vals = LoadResx(CultureResxPath(culture));
            foreach (var (key, baseText) in baseVals)
            {
                if (!vals.TryGetValue(key, out var text))
                    continue; // key parity is asserted by LocalizationStringsTests
                if (text == baseText && !BrandOrCoincidenceKeys.Contains(key))
                    problems.Add($"{culture}:{key} still equals the English value {baseText[..Math.Min(50, baseText.Length)]}");
            }
        }
        Assert.True(problems.Count == 0,
            "Untranslated (English placeholder) values remain:\n" + string.Join("\n", problems.Take(50)));
    }

    // ---------- 5. resx well-formedness ----------

    [Fact]
    public void AllResxFiles_AreXmlValid_WithNoDuplicateKeys()
    {
        var paths = new List<string> { BaseResxPath() };
        paths.AddRange(Cultures.Select(CultureResxPath));
        foreach (var path in paths)
        {
            var doc = XDocument.Load(path); // throws if malformed
            var names = doc.Root!.Elements("data")
                .Select(e => e.Attribute("name")?.Value)
                .Where(n => n != null)
                .Select(n => n!)
                .ToList();
            var dupes = names.GroupBy(n => n, StringComparer.Ordinal)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();
            Assert.True(dupes.Count == 0,
                $"{Path.GetFileName(path)} has duplicate keys: {string.Join(", ", dupes)}");
        }
    }

    // ---------- 6. ILocalizableForm implementations ----------

    [Fact]
    public void LiveSwitchableForms_ImplementILocalizableForm_WithPublicApplyLocalization()
    {
        var iface = typeof(ILocalizableForm);
        Type[] forms =
        {
            typeof(CrusaderWars.HomePage),
            typeof(CrusaderWars.Options),
            typeof(UC_GeneralOptions),
            typeof(UC_UnitsOptions),
            typeof(UC_CommandersAndKnightsOptions),
        };
        foreach (var t in forms)
        {
            Assert.True(iface.IsAssignableFrom(t), $"{t.FullName} does not implement ILocalizableForm");
            var method = t.GetMethod("ApplyLocalization", BindingFlags.Public | BindingFlags.Instance);
            Assert.NotNull(method);
            Assert.Equal(typeof(void), method!.ReturnType);
        }
    }

    // ---------- 7. P1/P2 gate: no hardcoded user-visible literals in UI code ----------

    private static readonly (string Name, Regex Pattern)[] UiLiteralPatterns =
    {
        ("Text",          new Regex(@"\.Text\s*=\s*\$?@?""([^""]*)""")),
        ("ToolTip",       new Regex(@"SetToolTip\([^,()]+,\s*\$?@?""([^""]*)""")),
        ("ToolTipTitle",  new Regex(@"ToolTipTitle\s*=\s*\$?@?""([^""]*)""")),
        ("HeaderText",    new Regex(@"HeaderText\s*=\s*\$?@?""([^""]*)""")),
        ("NullValue",     new Regex(@"\.NullValue\s*=\s*\$?@?""([^""]*)""")),
        ("MsgBoxMessage", new Regex(@"MessageBox\.Show\(\s*\$?@?""([^""]*)""")),
        ("MsgBoxTitle",   new Regex(@"MessageBox\.Show\([^,()""]+,\s*\$?@?""([^""]*)""")),
        ("DialogTitle",   new Regex(@"\.Title\s*=\s*\$?@?""([^""]*)""")),
    };

    private static readonly Regex Letters = new(@"[A-Za-z]{2}", RegexOptions.Compiled);

    [Fact]
    public void NoHardcodedUserVisibleStringLiterals_RemainInClientCode()
    {
        var root = RepoRoot();
        var appDir = Path.Combine(root, "CrusaderWars");
        var findings = new List<string>();

        foreach (var file in Directory.EnumerateFiles(appDir, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (rel.Contains("/bin/") || rel.Contains("/obj/"))
                continue;
            // LinuxSetup wizard scope decision is still pending with the EM (plan P3);
            // excluded here so this gate measures the agreed in-scope UI surface.
            if (rel.Contains("/LinuxSetup/"))
                continue;

            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var trimmed = lines[i].TrimStart();
                if (trimmed.StartsWith("//") || trimmed.StartsWith("*") || trimmed.StartsWith("/*"))
                    continue;

                foreach (var (name, pattern) in UiLiteralPatterns)
                {
                    var m = pattern.Match(lines[i]);
                    if (!m.Success)
                        continue;
                    var value = m.Groups[1].Value;
                    if (!Letters.IsMatch(value))
                        continue;                       // symbols/numbers only (e.g. "▲")
                    if (value.Contains('{'))
                        continue;                       // interpolated literal — covered by the GetString-literal gate
                    if (HardcodedAllowlist.Contains((rel, value)))
                        continue;
                    findings.Add($"{rel}:{i + 1} [{name}] {value[..Math.Min(70, value.Length)]}");
                    break;
                }
            }
        }

        Assert.True(findings.Count == 0,
            $"{findings.Count} hardcoded user-visible string literal(s) remain (P1/P2 in progress):\n" +
            string.Join("\n", findings.Take(80)));
    }
}