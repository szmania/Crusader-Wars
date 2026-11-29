using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using System.Windows.Forms;
using CrusaderWars.unit_mapper;

namespace CrusaderWars.client
{
    /// <summary>
    /// Prompts the user to map unresolved CK3 cultures/heritages to a culture available in the
    /// active unit mapper. A 60-second countdown auto-selects the best fuzzy match when the user
    /// does not respond. Selections are written to <see cref="CultureMappingOverrideStore"/>.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public partial class CultureMappingPopup : Form
    {
        private const int CountdownSeconds = 60;

        // Session-scoped "don't ask again" memory. The per-culture set is keyed by
        // culture|heritage; the global flag suppresses every future popup this session.
        private static readonly HashSet<string> _suppressedPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _suppressAll;

        private readonly List<CultureMappingFailure> _failures;
        private readonly string _mapperPath;
        private readonly System.Windows.Forms.Timer _countdownTimer;
        private int _secondsRemaining = CountdownSeconds;
        private bool _autoAccepted;

        private CultureMappingPopup(List<CultureMappingFailure> failures, string mapperPath)
        {
            _failures = failures ?? new List<CultureMappingFailure>();
            _mapperPath = mapperPath ?? string.Empty;

            InitializeComponent();

            _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _countdownTimer.Tick += CountdownTimer_Tick;

            LoadFailures();
            UpdateCountdownLabel();
        }

        /// <summary>
        /// Shows the culture mapping dialog. Returns <see cref="DialogResult.OK"/> when the user
        /// confirms (or the countdown auto-accepts), otherwise <see cref="DialogResult.Cancel"/>.
        /// Confirmed selections are stored in <see cref="CultureMappingOverrideStore"/>.
        /// </summary>
        public static DialogResult ShowDialog(List<CultureMappingFailure> failures, string mapperPath)
        {
            if (failures == null || failures.Count == 0)
                return DialogResult.OK;

            // Respect the session-scoped "don't ask again" choices.
            if (_suppressAll)
            {
                Program.Logger.Debug("CultureMappingPopup: suppressed for all hybrid cultures (session).");
                return DialogResult.Cancel;
            }

            var pending = failures
                .Where(f => !_suppressedPairs.Contains(PairKey(f)))
                .ToList();
            if (pending.Count == 0)
            {
                Program.Logger.Debug("CultureMappingPopup: all failures suppressed for this session.");
                return DialogResult.Cancel;
            }

            Program.Logger.Debug($"CultureMappingPopup: showing for {pending.Count} unmapped culture(s).");
            using (var popup = new CultureMappingPopup(pending, mapperPath))
            {
                return popup.ShowDialog();
            }
        }

        private static string PairKey(CultureMappingFailure f) =>
            (string.IsNullOrEmpty(f.CultureName) ? f.CultureId : f.CultureName) + "|" + f.Heritage;

        private void LoadFailures()
        {
            listBoxFailures.Items.Clear();
            foreach (var failure in _failures)
            {
                string culture = string.IsNullOrEmpty(failure.CultureName) ? failure.CultureId : failure.CultureName;
                string heritage = failure.Heritage;
                string twFaction = string.Empty;
                if (!string.IsNullOrEmpty(heritage) && !string.IsNullOrEmpty(_mapperPath))
                {
                    try
                    {
                        twFaction = UnitMappers_BETA.GetAttilaFaction(culture, heritage);
                        if (string.IsNullOrEmpty(twFaction))
                        {
                            twFaction = "(none)";
                        }
                    }
                    catch (Exception ex)
                    {
                        Program.Logger.Debug($"Error getting TW faction for '{culture}/{heritage}': {ex.Message}");
                        twFaction = "(error)";
                    }
                }
                else
                {
                    twFaction = "(none)";
                }
                string display = twFaction != "(none)" && twFaction != "(error)"
                    ? $"{culture}  (heritage: {heritage}) -> {twFaction}"
                    : $"{culture}  (heritage: {heritage}) [{twFaction}]";
                listBoxFailures.Items.Add(display);
            }

            if (listBoxFailures.Items.Count > 0)
                listBoxFailures.SelectedIndex = 0;
        }

        private CultureMappingFailure? SelectedFailure =>
            listBoxFailures.SelectedIndex >= 0 && listBoxFailures.SelectedIndex < _failures.Count
                ? _failures[listBoxFailures.SelectedIndex]
                : null;

        private void listBoxFailures_SelectedIndexChanged(object? sender, EventArgs e)
        {
            PopulateCultures();
            ResetCountdown();
        }

        private void listBoxCultures_SelectedIndexChanged(object? sender, EventArgs e)
        {
            ResetCountdown();
        }

        private void PopulateCultures()
        {
            listBoxCultures.BeginUpdate();
            listBoxCultures.Items.Clear();

            var failure = SelectedFailure;
            if (failure == null)
            {
                listBoxCultures.EndUpdate();
                return;
            }

            string filter = textBoxSearch.Text?.Trim() ?? string.Empty;
            var cultures = failure.AvailableCultures ?? new List<(string Heritage, string CultureName, string CultureId, string Faction)>();

            var ordered = cultures
                .Where(c => string.IsNullOrEmpty(filter)
                    || c.CultureName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                    || c.Heritage.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(c => c.Heritage, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.CultureName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            string? lastHeritage = null;
            foreach (var culture in ordered)
            {
                if (!string.Equals(culture.Heritage, lastHeritage, StringComparison.OrdinalIgnoreCase))
                {
                    listBoxCultures.Items.Add($"=== {culture.Heritage} ===");
                    lastHeritage = culture.Heritage;
                }
                listBoxCultures.Items.Add(new CultureChoice(culture.CultureName, culture.CultureId, culture.Heritage, culture.Faction));
            }

            // Pre-select the best fuzzy match so the countdown and OK have a sensible default.
            var best = FindBestMatch(failure);
            if (best != null)
            {
                for (int i = 0; i < listBoxCultures.Items.Count; i++)
                {
                    if (listBoxCultures.Items[i] is CultureChoice choice
                        && string.Equals(choice.CultureId, best.CultureId, StringComparison.OrdinalIgnoreCase))
                    {
                        listBoxCultures.SelectedIndex = i;
                        break;
                    }
                }
            }
        }

        private CultureChoice? FindBestMatch(CultureMappingFailure failure)
        {
            var cultures = failure.AvailableCultures;
            if (cultures == null || cultures.Count == 0)
                return null;

            // Heritage-first fallback: when the failed culture has no mapper entry but its
            // heritage maps to a TW faction, pre-select a culture of that same heritage that
            // carries a faction, so the user can keep the heritage match or pick another.
            string heritage = failure.Heritage ?? string.Empty;

            // When the heritage itself maps to a TW faction, prefer a culture of that same
            // heritage whose faction matches it, so the pre-selected / auto-applied choice
            // resolves to the same faction the silent fallback used.
            string heritageFaction = failure.HeritageFaction ?? string.Empty;
            if (!string.IsNullOrEmpty(heritageFaction))
            {
                var sameFactionMatch = cultures
                    .Where(c => string.Equals(c.Heritage, heritage, StringComparison.OrdinalIgnoreCase)
                                && string.Equals(c.Faction, heritageFaction, StringComparison.OrdinalIgnoreCase))
                    .Select(c => new CultureChoice(c.CultureName, c.CultureId, c.Heritage, c.Faction))
                    .OrderBy(c => c.CultureName, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (sameFactionMatch != null)
                    return sameFactionMatch;
            }
            if (!string.IsNullOrEmpty(heritage) && !heritage.Equals("not_found", StringComparison.OrdinalIgnoreCase))
            {
                var heritageMatch = cultures
                    .Where(c => string.Equals(c.Heritage, heritage, StringComparison.OrdinalIgnoreCase)
                                && !string.IsNullOrEmpty(c.Faction))
                    .Select(c => new CultureChoice(c.CultureName, c.CultureId, c.Heritage, c.Faction))
                    .OrderBy(c => c.Faction, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.CultureName, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (heritageMatch != null)
                    return heritageMatch;
            }

            string target = failure.CultureName ?? string.Empty;
            return cultures
                .Select(c => new CultureChoice(c.CultureName, c.CultureId, c.Heritage, c.Faction))
                .OrderBy(c => ScoreMatch(target, c.CultureName))
                .ThenBy(c => c.CultureName, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }

        private static int ScoreMatch(string target, string candidate)
        {
            if (string.IsNullOrEmpty(target) || string.IsNullOrEmpty(candidate))
                return int.MaxValue;
            if (string.Equals(target, candidate, StringComparison.OrdinalIgnoreCase))
                return 0;
            if (candidate.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0
                || target.IndexOf(candidate, StringComparison.OrdinalIgnoreCase) >= 0)
                return 1;
            return 2 + Levenshtein(target.ToLowerInvariant(), candidate.ToLowerInvariant());
        }

        private static int Levenshtein(string a, string b)
        {
            var costs = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) costs[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int previous = costs[0];
                costs[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int current = costs[j];
                    costs[j] = Math.Min(Math.Min(costs[j] + 1, costs[j - 1] + 1),
                        previous + (a[i - 1] == b[j - 1] ? 0 : 1));
                    previous = current;
                }
            }
            return costs[b.Length];
        }

        private void textBoxSearch_TextChanged(object? sender, EventArgs e)
        {
            PopulateCultures();
            ResetCountdown();
        }

        private void CountdownTimer_Tick(object? sender, EventArgs e)
        {
            _secondsRemaining--;
            UpdateCountdownLabel();
            if (_secondsRemaining <= 0)
            {
                _countdownTimer.Stop();
                AutoAcceptBestMatch();
            }
        }

        // Any user interaction resets the countdown so the dialog never auto-accepts
        // while the user is actively choosing.
        private void ResetCountdown()
        {
            if (_autoAccepted) return;
            _secondsRemaining = CountdownSeconds;
            UpdateCountdownLabel();
        }

        private void UpdateCountdownLabel()
        {
            labelCountdown.Text = $"Auto-selecting best match in {_secondsRemaining}s";
        }

        private void AutoAcceptBestMatch()
        {
            _autoAccepted = true;
            var failure = SelectedFailure;
            if (failure != null)
            {
                var best = FindBestMatch(failure);
                if (best != null)
                {
                    Program.Logger.Debug($"CultureMappingPopup: countdown expired, auto-selecting '{best.CultureName}' for '{failure.CultureName}'.");
                    ApplySelection(failure, best);
                }
                else
                {
                    Program.Logger.Debug($"CultureMappingPopup: countdown expired with no available culture for '{failure.CultureName}'.");
                }
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        private void buttonOK_Click(object? sender, EventArgs e)
        {
            var failure = SelectedFailure;
            var choice = listBoxCultures.SelectedItem as CultureChoice;
            if (failure != null && choice != null)
                ApplySelection(failure, choice);

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ApplySelection(CultureMappingFailure failure, CultureChoice choice)
        {
            string cultureName = string.IsNullOrEmpty(failure.CultureName) ? failure.CultureId : failure.CultureName;
            CultureMappingOverrideStore.Set(cultureName, failure.Heritage, choice.Faction);
            Program.Logger.Debug($"CultureMappingPopup: override '{cultureName}/{failure.Heritage}' -> '{choice.CultureName}'.");

            // "Don't ask again for this hybrid culture": remember for the rest of the session.
            if (checkBoxDontAskThisCulture.Checked)
                _suppressedPairs.Add(PairKey(failure));

            // "Don't ask again for any hybrid culture": apply this choice to every failure
            // and suppress all future prompts this session.
            if (checkBoxDontAskAny.Checked)
            {
                _suppressAll = true;
                foreach (var other in _failures)
                {
                    string otherName = string.IsNullOrEmpty(other.CultureName) ? other.CultureId : other.CultureName;
                    CultureMappingOverrideStore.Set(otherName, other.Heritage, choice.Faction);
                }
            }
        }

        private void buttonCancel_Click(object? sender, EventArgs e)
        {
            Program.Logger.Debug("CultureMappingPopup: cancelled — no overrides written.");
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _countdownTimer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _countdownTimer.Stop();
            base.OnFormClosing(e);
        }

        private sealed class CultureChoice
        {
            public string CultureName { get; }
            public string CultureId { get; }
            public string Heritage { get; }
            public string Faction { get; }

            public CultureChoice(string cultureName, string cultureId, string heritage, string faction = "")
            {
                CultureName = cultureName;
                CultureId = cultureId;
                Heritage = heritage;
                Faction = faction;
            }

            public override string ToString() => string.IsNullOrEmpty(Faction) 
                ? $"    {CultureName}" 
                : $"    {CultureName} -> {Faction}";
        }
    }
}
