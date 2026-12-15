using System.Xml.Linq;
using System.Text.RegularExpressions;

namespace CrusaderWars.Tests;

/// <summary>
/// CC-328 regression suite for the Strings.resx localization pipeline.
/// Catches the defect classes found during the P1 audit:
///   1. English text passed as a LocalizationService.GetString() key (renders verbatim in every language),
///   2. culture resx drifting from the base resx (missing/extra keys),
///   3. format placeholders ({0}/{1}) dropped in a translation, or a culture value left empty.
/// Pure static file analysis: no UI, no game process, deterministic.
/// </summary>
public class LocalizationStringsTests
{
    private static readonly string[] Cultures =
        { "de", "es", "fr", "ja", "ko", "pl", "pt", "ru", "tr", "zh-CN" };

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

    [Fact]
    public void BaseResx_IsNotEmpty()
    {
        Assert.NotEmpty(LoadResx(BaseResxPath()));
    }

    [Fact]
    public void AllCultures_HaveExactlyTheBaseKeys()
    {
        var baseKeys = new HashSet<string>(LoadResx(BaseResxPath()).Keys, StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var culture in Cultures)
        {
            var keys = new HashSet<string>(LoadResx(CultureResxPath(culture)).Keys, StringComparer.Ordinal);
            var missing = baseKeys.Except(keys).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var extra = keys.Except(baseKeys).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (missing.Count > 0) problems.Add($"{culture} missing keys: {string.Join(", ", missing)}");
            if (extra.Count > 0) problems.Add($"{culture} extra keys not in base: {string.Join(", ", extra)}");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void GetStringLiteralKeys_ExistInBaseResx()
    {
        var baseKeys = new HashSet<string>(LoadResx(BaseResxPath()).Keys, StringComparer.Ordinal);
        var pattern = new Regex("LocalizationService\\.GetString\\(\\s*\"([^\"]+)\"");
        var offenders = new SortedSet<string>(StringComparer.Ordinal);
        var root = RepoRoot();

        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "CrusaderWars"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains("\\bin\\", StringComparison.OrdinalIgnoreCase) ||
                file.Contains("\\obj\\", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (Match m in pattern.Matches(File.ReadAllText(file)))
            {
                var key = m.Groups[1].Value;
                if (!baseKeys.Contains(key))
                    offenders.Add($"{Path.GetRelativePath(root, file)} -> \"{key}\"");
            }
        }

        Assert.True(offenders.Count == 0,
            "LocalizationService.GetString() called with a literal that is not a key in Strings.resx " +
            "(English text passed as key renders verbatim in every language):\n" +
            string.Join("\n", offenders));
    }

    [Fact]
    public void CultureValues_KeepBasePlaceholders_AndAreNotEmpty()
    {
        var baseVals = LoadResx(BaseResxPath());
        var ph = new Regex("\\{(\\d+)\\}");
        var problems = new List<string>();

        foreach (var culture in Cultures)
        {
            var vals = LoadResx(CultureResxPath(culture));
            foreach (var (key, baseText) in baseVals)
            {
                if (!vals.TryGetValue(key, out var text))
                    continue; // key parity is asserted by AllCultures_HaveExactlyTheBaseKeys

                if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(baseText))
                {
                    problems.Add($"{culture}:{key} is empty while base is not");
                    continue;
                }

                var expected = new HashSet<string>(ph.Matches(baseText).Select(m => m.Groups[1].Value));
                var actual = new HashSet<string>(ph.Matches(text).Select(m => m.Groups[1].Value));
                if (!expected.SetEquals(actual))
                {
                    problems.Add($"{culture}:{key} placeholders expected " +
                        $"[{string.Join(",", expected.OrderBy(x => x, StringComparer.Ordinal))}] got " +
                        $"[{string.Join(",", actual.OrderBy(x => x, StringComparer.Ordinal))}]");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
