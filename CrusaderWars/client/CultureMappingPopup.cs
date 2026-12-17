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
    /// active unit mapper. Selections are written to <see cref="CultureMappingOverrideStore"/>.
    /// The dialog stays open until the user confirms or cancels (no auto-accept timer).
    /// </summary>
    [SupportedOSPlatform("windows")]
    public partial class CultureMappingPopup : Form
    {
        // Session-scoped "don't ask again" memory. The per-culture set is keyed by
        // culture|heritage; the global flag suppresses every future popup this session.
        private static readonly HashSet<string> _suppressedPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _suppressAll;

        private readonly List<CultureMappingFailure> _failures;
        private readonly string _mapperPath;
        // Tracks failures the user has explicitly swapped via the Swap button, keyed by
        // PairKey (culture|heritage). OK skips these so the best-match selection cannot
        // overwrite the user's chosen override.
        private readonly HashSet<string> _swappedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private CultureMappingPopup(List<CultureMappingFailure> failures, string mapperPath)
        {
            _failures = failures ?? new List<CultureMappingFailure>();
            _mapperPath = mapperPath ?? string.Empty;

            InitializeComponent();

            LoadFailures();
        }

        /// <summary>
        /// Shows the culture mapping dialog. Returns <see cref="DialogResult.OK"/> when the user
        /// confirms, otherwise <see cref="DialogResult.Cancel"/>.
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
        }

        private void listBoxCultures_SelectedIndexChanged(object? sender, EventArgs e)
        {
        }

        private void PopulateCultures()
        {
            listBoxCultures.BeginUpdate();
            try
            {
                listBoxCultures.Items.Clear();

                var failure = SelectedFailure;
                if (failure == null)
                {
                    return;
                }

                string filter = textBoxSearch.Text?.Trim() ?? string.Empty;
                var cultures = failure.AvailableCultures ?? new List<(string Heritage, string CultureName, string CultureId, string Faction)>();

                var ordered = cultures
                    .Where(c => string.IsNullOrEmpty(filter)
                        || c.CultureName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                        || c.Heritage.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                        || c.Faction.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(c => c.Heritage, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.CultureName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                string? lastHeritage = null;
                foreach (var culture in ordered)
                {
                    if (!string.Equals(culture.Heritage, lastHeritage, StringComparison.OrdinalIgnoreCase))
                    {
                        // The current culture is the first of its heritage group; its faction
                        // carries the heritage-level faction via the GetAvailableCultures fallback.
                        listBoxCultures.Items.Add(BuildHeritageHeader(culture.Heritage, culture.Faction));
                        lastHeritage = culture.Heritage;
                    }
                    listBoxCultures.Items.Add(new CultureChoice(culture.CultureName, culture.CultureId, culture.Heritage, culture.Faction));
                }

                if (!string.IsNullOrEmpty(filter))
                {
                    // With a filter, highlight the first matching culture so the selection
                    // follows what was typed (Enter cycles to the next match).
                    var matches = GetMatchIndexes();
                    if (matches.Count > 0)
                        listBoxCultures.SelectedIndex = matches[0];
                }
                else
                {
                    // Pre-select the best fuzzy match so OK has a sensible default.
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
            }
            finally
            {
                // An exception mid-populate must never leave the ListBox in update
                // mode (unpaintable/unscrollable).
                listBoxCultures.EndUpdate();
            }
        }

        private static string BuildHeritageHeader(string heritage, string? faction) =>
            string.IsNullOrEmpty(faction)
                ? $"=== {heritage} ==="
                : $"=== {heritage} -> {faction} ===";

        /// <summary>True when a culture choice matches the current search filter
        /// (culture name, heritage, or TW faction).</summary>
        private static bool MatchesFilter(CultureChoice choice, string filter) =>
            string.IsNullOrEmpty(filter)
            || choice.CultureName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
            || choice.Heritage.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
            || choice.Faction.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Indexes of the CultureChoice items in listBoxCultures that match the
        /// current search filter ('=== Heritage ===' header strings are skipped).</summary>
        private List<int> GetMatchIndexes()
        {
            string filter = textBoxSearch.Text?.Trim() ?? string.Empty;
            var matches = new List<int>();
            for (int i = 0; i < listBoxCultures.Items.Count; i++)
            {
                if (listBoxCultures.Items[i] is CultureChoice choice && MatchesFilter(choice, filter))
                    matches.Add(i);
            }
            return matches;
        }

        /// <summary>
        /// Cycles the cultures-list selection to the next match of the current search
        /// filter (wrap-around). Selects the first match when nothing is selected yet.
        /// </summary>
        private void SelectNextMatch()
        {
            var matches = GetMatchIndexes();
            if (matches.Count == 0) return;

            int pos = matches.IndexOf(listBoxCultures.SelectedIndex);
            listBoxCultures.SelectedIndex = pos >= 0 ? matches[(pos + 1) % matches.Count] : matches[0];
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
            // heritage whose faction matches it, so the pre-selected choice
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
        }

        /// <summary>
        /// Enter in the search box cycles to the next match and is consumed here, so it
        /// never reaches the form's default-button handling (which would close the dialog).
        /// The form's AcceptButton is intentionally unset in the Designer.
        /// </summary>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter && ActiveControl == textBoxSearch)
            {
                SelectNextMatch();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        /// <summary>
        /// Applies the culture selected on the right to the failure selected on the left,
        /// then refreshes the left list so the row shows the new mapping. The dialog stays open.
        /// </summary>
        private void buttonSwap_Click(object? sender, EventArgs e)
        {
            var failure = SelectedFailure;
            var choice = listBoxCultures.SelectedItem as CultureChoice;
            if (failure == null || choice == null)
            {
                MessageBox.Show(LocalizationService.GetString("CM_SelectionRequired"), LocalizationService.GetString("CM_SelectionRequiredTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string cultureName = string.IsNullOrEmpty(failure.CultureName) ? failure.CultureId : failure.CultureName;
            CultureMappingOverrideStore.Set(cultureName, failure.Heritage, choice.Faction);
            Program.Logger.Debug($"CultureMappingPopup: override '{cultureName}/{failure.Heritage}' -> '{choice.CultureName}'.");

            _swappedKeys.Add(PairKey(failure));

            int selectedIndex = listBoxFailures.SelectedIndex;
            LoadFailures();
            listBoxFailures.Invalidate();

            // Advance to the next failure (wrap to the first) so the user can swap through
            // the list without re-selecting each row manually.
            if (listBoxFailures.Items.Count > 0)
                listBoxFailures.SelectedIndex = (selectedIndex + 1) % listBoxFailures.Items.Count;
        }

        // WinForms sends the mouse wheel to the focused control, so focus the list
        // under the cursor to make the wheel scroll it without clicking.
        private void listBoxCultures_MouseEnter(object? sender, EventArgs e) => listBoxCultures.Focus();

        private void listBoxFailures_MouseEnter(object? sender, EventArgs e) => listBoxFailures.Focus();

        private void buttonOK_Click(object? sender, EventArgs e)
        {
            var failure = SelectedFailure;
            var choice = listBoxCultures.SelectedItem as CultureChoice;
            if (failure != null && choice != null && !_swappedKeys.Contains(PairKey(failure)))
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

        private void listBoxFailures_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _failures.Count) return;

            var failure = _failures[e.Index];
            bool isSwapped = _swappedKeys.Contains(PairKey(failure));
            bool isSelected = (e.State & DrawItemState.Selected) != 0;

            e.DrawBackground();

            Color textColor = isSwapped
                ? (isSelected ? Color.LightGreen : Color.MediumSeaGreen)
                : (isSelected ? SystemColors.HighlightText : listBoxFailures.ForeColor);

            string text = listBoxFailures.Items[e.Index]?.ToString() ?? string.Empty;
            using (var brush = new SolidBrush(textColor))
            {
                e.Graphics.DrawString(text, e.Font, brush, e.Bounds);
            }

            e.DrawFocusRectangle();
        }

        private void buttonCancel_Click(object? sender, EventArgs e)
        {
            Program.Logger.Debug("CultureMappingPopup: cancelled — no overrides written.");
            DialogResult = DialogResult.Cancel;
            Close();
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
