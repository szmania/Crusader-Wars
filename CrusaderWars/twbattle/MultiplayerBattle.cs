using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CrusaderWars.client;
using CrusaderWars.data.save_file;

namespace CrusaderWars.twbattle
{
    /// <summary>
    /// Battles from a CK3 multiplayer game. CK3 stays open and paused for everyone, so the result can't go into a save.
    /// The app writes it into cc_mp_result.gui of the CK3 mod instead, as calls to the mod's script buttons. CK3 runs with
    /// -filewatcher, so it loads the changed file at once and applies the result.
    /// The CK3 side is described in common/scripted_guis/05_cc_multiplayer.txt of the mod.
    /// </summary>
    internal static class MultiplayerBattle
    {
        private const string SaveName = "cc_mp_battle.ck3";
        private const string ResultFile = @"gui\custom_gui\cc_mp_result.gui";
        // CK3's checksum includes the file, so the mod's own version has to come back exactly as it was.
        private const string EmptyResultCopy = @".\data\tw_battle\cc_mp_result_empty.gui";
        private const string GamestatePath = @".\data\save_file_data\gamestate_file\gamestate";
        private const int CallsPerState = 10;

        /// <summary>True from the click on the multiplayer button until the next battle is read.</summary>
        public static bool IsActive { get; private set; }
        /// <summary>True if the players cancelled the last battle in CK3.</summary>
        public static bool WasCancelled { get; private set; }

        private static int _battle;
        private static DateTime _exportTime;
        private static string _resultPath = string.Empty;
        // IDs in the order of the mod's lists. The script buttons take positions, because scripts can't look up an ID.
        private static List<string> _armies = new List<string>();
        private static List<string> _regiments = new List<string>();
        private static List<string> _characters = new List<string>();

        /// <summary>Finds out whether the battle comes from a multiplayer game, and returns the text of that battle.</summary>
        public static string ReadLog(string log)
        {
            int start = log.LastIndexOf("Log.ClearAll", StringComparison.Ordinal);
            string lastBattle = start >= 0 ? log.Substring(start) : log;
            Match match = Regex.Match(lastBattle, @"Multiplayer:(\d+)");

            IsActive = match.Success;
            WasCancelled = false;
            if (!IsActive) return log;

            _battle = int.Parse(match.Groups[1].Value);
            _exportTime = DateTime.Now;
            Program.Logger.Debug($"Multiplayer battle {_battle}. CK3 stays open.");

            _resultPath = LandedTitles.FindModFile(ResultFile)
                ?? throw new FileNotFoundException($"'{ResultFile}' was not found in the active CK3 mods.");
            if (IsResult(File.ReadAllText(_resultPath))) RemoveResult();
            else File.Copy(_resultPath, EmptyResultCopy, true);
            return lastBattle;
        }

        /// <summary>
        /// Puts the mod's empty file back if the app was closed before it could do so. Has to run before CK3 starts,
        /// or CK3's checksum differs from the other player's.
        /// </summary>
        public static void RemoveOldResult()
        {
            try
            {
                string? path = LandedTitles.FindModFile(ResultFile);
                if (path == null || !IsResult(File.ReadAllText(path))) return;

                Program.Logger.Debug("Removing the result of an earlier multiplayer battle.");
                _resultPath = path;
                RemoveResult();
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Could not check for an old multiplayer result: {ex.Message}");
            }
        }

        /// <summary>The multiplayer button saves under a fixed name. Waits until that save is there.</summary>
        public static async Task<FileInfo> WaitForSave(string saveFolder, CancellationToken token)
        {
            var save = new FileInfo(Path.Combine(saveFolder, SaveName));
            for (int i = 0; i < 60; i++)
            {
                save.Refresh();
                if (save.Exists && save.LastWriteTime > _exportTime.AddMinutes(-1)) return save;
                await Task.Delay(1000, token);
            }
            throw new FileNotFoundException($"CK3 did not write the save '{SaveName}'. If 'Save to Cloud' is ticked in CK3's save menu, untick it.");
        }

        /// <summary>
        /// Makes sure before the battle that CK3 will notice the result: CK3 reports cc_mp_ready when it loads the empty file.
        /// Without -filewatcher or debug mode, it never loads it again.
        /// </summary>
        public static async Task CheckFileLoading(CancellationToken token)
        {
            for (int i = 0; i < 40; i++)
            {
                if (i % 10 == 0) RemoveResult();
                await Task.Delay(500, token);
                string log = ReadConsoleLog();
                if (log.LastIndexOf("cc_mp_ready", StringComparison.Ordinal) > log.LastIndexOf("Keyword:", StringComparison.Ordinal))
                {
                    Program.Logger.Debug("CK3 loads changed files.");
                    return;
                }
            }
            throw new InvalidOperationException(LocalizationService.GetString("MultiplayerNoFileLoading"));
        }

        /// <summary>Reads the positions of the armies, regiments and characters from the save, and checks that it is the right one.</summary>
        public static void ReadPositions(List<Army> attackers, List<Army> defenders)
        {
            if (!IsActive) return;

            _armies = new List<string>();
            _regiments = new List<string>();
            _characters = new List<string>();
            var lists = new Dictionary<string, List<string>>
            {
                ["name=\"cc_mp_armies\""] = _armies,
                ["name=\"cc_mp_regiments\""] = _regiments,
                ["name=\"cc_mp_characters\""] = _characters
            };

            int savedBattle = 0;
            bool isBattleNumber = false;
            List<string>? list = null;
            foreach (string rawLine in File.ReadLines(GamestatePath))
            {
                string line = rawLine.Trim();
                if (line == "flag=cc_mp_battle") isBattleNumber = true;
                else if (lists.TryGetValue(line, out var found)) list = found;
                else if (list != null && line.StartsWith("type=")) list.Add("0"); // CK3 leaves out "identity" if the ID is 0
                else if (line.StartsWith("identity="))
                {
                    string id = line.Substring("identity=".Length);
                    if (isBattleNumber) savedBattle = (int)(long.Parse(id) / 100000); // CK3 saves numbers times 100000
                    else if (list != null && list.Count > 0) list[^1] = id;
                    isBattleNumber = false;
                }
                else if (line.StartsWith("duration=") && list != null)
                {
                    if (list == _characters) break; // The last one
                    list = null;
                }
            }

            Program.Logger.Debug($"Multiplayer save: battle {savedBattle}, {_armies.Count} armies, {_regiments.Count} men-at-arms regiments, {_characters.Count} characters.");
            if (savedBattle != _battle)
                throw new InvalidDataException($"The save belongs to multiplayer battle {savedBattle}, not to battle {_battle}.");
            string? missing = attackers.Concat(defenders).Select(army => army.ID).FirstOrDefault(id => !_armies.Contains(id));
            if (missing != null)
                throw new InvalidDataException($"Army {missing} is missing in the multiplayer data of the save.");
        }

        /// <summary>Hands the result over to CK3 and waits until CK3 has applied it.</summary>
        public static async Task ApplyResult(HomePage form, List<Army> attackers, List<Army> defenders, bool attackerWon, CancellationToken token)
        {
            // Happens after "Continue battle" without restarting Attila. Would look like a battle without losses.
            if (!attackers.Concat(defenders).Any(army => army.CasualitiesReports.Any()))
                throw new InvalidDataException("None of the units in Attila's result belongs to this battle.");

            string result = CreateResult(attackers, defenders, attackerWon);
            Program.Logger.Debug($"Result of multiplayer battle {_battle}:\n{result}");

            form.infoLabel.Text = LocalizationService.GetString("MultiplayerApplyingResult");
            bool isWritten = false;
            bool wasClosed = false;
            while (!token.IsCancellationRequested)
            {
                string log = ReadConsoleLog();
                if (Regex.IsMatch(log, $@"cc_mp_cancelled:{_battle}\b"))
                {
                    Program.Logger.Debug("The battle was cancelled in CK3.");
                    WasCancelled = true;
                    MessageBox.Show(form, LocalizationService.GetString("MultiplayerBattleCancelled"), LocalizationService.GetString("AppTitle"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;
                }
                if (isWritten && Regex.IsMatch(log, $@"cc_mp_applied:{_battle}\b"))
                {
                    Program.Logger.Debug("CK3 has applied the result.");
                    break;
                }

                if (Process.GetProcessesByName("ck3").Length == 0)
                {
                    // The empty file has to be back before CK3 starts, or the checksum differs from the other player's.
                    if (isWritten) RemoveResult();
                    isWritten = false;
                    if (!wasClosed)
                    {
                        Program.Logger.Debug("CK3 is closed. Waiting until the game is loaded again.");
                        form.infoLabel.Text = LocalizationService.GetString("MultiplayerCK3Closed");
                        DataSearch.ClearLogFile();
                        HomePage.Games.StartCrusaderKingsProcess();
                    }
                    wasClosed = true;
                }
                // The empty file reports cc_mp_ready as soon as a game is loaded.
                else if (!isWritten && (!wasClosed || log.Contains("cc_mp_ready")))
                {
                    WriteResultFile(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(result)).ToArray());
                    isWritten = true;
                }
                await Task.Delay(500, CancellationToken.None);
            }
            RemoveResult();
        }

        private static string CreateResult(List<Army> attackers, List<Army> defenders, bool attackerWon)
        {
            var calls = new List<(string name, string values)>();
            var injuries = new List<(string name, string values)>();
            var deaths = new List<(string name, string values)>();
            int loserDead = 0;
            int loserLeft = 0;

            foreach (Army army in attackers.Concat(defenders))
            {
                bool isAttacker = army.CombatSide == "attacker";
                bool hasLost = isAttacker != attackerWon;

                // CK3's own battle days have already cost some men, so everything is compared with the men in the save.
                int menAtArmsBefore = 0;
                int menAtArmsLeft = 0;
                var levies = army.ArmyRegiments.Where(x => x.Type == RegimentType.Levy).SelectMany(x => x.Regiments).ToList();
                int before = levies.Sum(x => x.SoldiersInSave);
                int left = Math.Min(before, GetMenLeft(army, levies, army.CasualitiesReports.Where(x => x.GetUnitType() == RegimentType.Levy)));

                var armyRegimentCalls = new List<(string name, string values)>();
                bool isRegimentChanged = false;
                foreach (ArmyRegiment armyRegiment in army.ArmyRegiments.Where(x => x.Type == RegimentType.MenAtArms))
                {
                    var reports = army.CasualitiesReports.Where(x => x.GetUnitType() == RegimentType.MenAtArms && x.GetTypeName() == armyRegiment.MAA_Name).ToList();
                    var sameCulture = reports.Where(x => x.GetCulture()?.ID == armyRegiment.Regiments.FirstOrDefault()?.Culture?.ID).ToList();
                    if (sameCulture.Any()) reports = sameCulture;

                    foreach (var regiment in armyRegiment.Regiments.GroupBy(x => x.ID))
                    {
                        int regimentBefore = regiment.Sum(x => x.SoldiersInSave);
                        int regimentLeft = GetMenLeft(army, regiment.ToList(), reports);
                        menAtArmsBefore += regimentBefore;
                        menAtArmsLeft += regimentLeft;
                        isRegimentChanged |= regimentLeft != regimentBefore;
                        armyRegimentCalls.Add(("cc_mp_regiment", $"cc_index={Position(_regiments, regiment.Key)} cc_men={regimentLeft}"));
                    }
                }

                // cc_mp_army takes men from every regiment of the army, so each one needs its number afterwards. CK3 only
                // updates the size of the army when it loses men, so another man is taken then. He is left alive here first.
                string armyPosition = $"cc_index={Position(_armies, army.ID)}";
                bool hasRegimentCalls = armyRegimentCalls.Any() && (left < before || isRegimentChanged);
                int leftAtFirst = hasRegimentCalls ? Math.Min(before, left + 1) : left;
                if (leftAtFirst < before)
                    calls.Add(("cc_mp_army", $"{armyPosition} cc_loss={(1 - (double)leftAtFirst / before).ToString("0.#####", CultureInfo.InvariantCulture)}"));
                if (hasRegimentCalls)
                {
                    calls.AddRange(armyRegimentCalls);
                    calls.Add(("cc_mp_army", $"{armyPosition} cc_loss=0"));
                    calls.AddRange(armyRegimentCalls);
                }
                if (hasLost)
                {
                    loserDead += Math.Max(0, before + menAtArmsBefore - left - menAtArmsLeft);
                    loserLeft += left + menAtArmsLeft;
                }

                foreach (var (id, isSlain, wound, isPrisoner) in GetFallenCharacters(army, hasLost))
                {
                    if (isSlain) deaths.Add(("cc_mp_death", $"cc_index={Position(_characters, id)}"));
                    else if (wound > 0 || isPrisoner)
                        injuries.Add(("cc_mp_injury", $"cc_index={Position(_characters, id)} cc_wound={wound} cc_captor={(!isPrisoner ? 0 : isAttacker ? 2 : 1)}"));
                }
            }

            calls.Add(("cc_mp_end_battle", $"cc_winner={(attackerWon ? 1 : 2)} cc_dead={loserDead} cc_wiped_out={(loserLeft == 0 ? 1 : 0)}"));
            calls.AddRange(injuries.Distinct());
            calls.AddRange(deaths.Distinct());
            calls.Add(("cc_mp_finish", ""));
            // A position of 0 means that the mod doesn't know the regiment or character. CK3 can't apply such a call.
            foreach (var call in calls.Where(x => x.values.StartsWith("cc_index=0 ") || x.values == "cc_index=0").ToList())
            {
                Program.Logger.Debug($"WARNING: not in CK3's lists, skipped: {call.name} {call.values}");
                calls.Remove(call);
            }
            return CreateResultFile(calls);
        }

        /// <summary>
        /// Men left after the battle: the share of the men who survived in all Attila units of these regiments. A big
        /// regiment is split into several units, and levies are mixed.
        /// Regiments that were not in the battle (no unit found for them, or siege engines switched off) keep their men.
        /// </summary>
        private static int GetMenLeft(Army army, List<Regiment> regiments, IEnumerable<UnitCasualitiesReport> reports)
        {
            int starting = 0;
            int alive = 0;
            foreach (var report in reports)
            {
                // The report's own starting number is wrong for siege engines and with a battle scale other than 100%, so
                // the men who were sent to Attila count. The report's survivors are scaled back up, the men sent are not.
                Match unitId = Regex.Match(report.Script, @"_(\d+)_CULTURE");
                Unit? unit = army.Units.FirstOrDefault(x => unitId.Success && x.UniqueID == int.Parse(unitId.Groups[1].Value));
                int unitStarting = unit?.GetOriginalSoldiers() ?? report.GetStarting();
                int unitAlive = report.GetAliveAfterPursuit() != -1 ? report.GetAliveAfterPursuit() : report.GetAliveBeforePursuit();
                starting += unitStarting;
                alive += Math.Min(unitStarting, (int)Math.Round(unitAlive * ModOptions.GetBattleScale() / 100.0));
            }
            if (starting == 0) return regiments.Sum(x => x.SoldiersInSave);
            return (int)Math.Round(regiments.Sum(x => x.SoldiersAtStart) * (double)alive / starting);
        }

        private static IEnumerable<(string id, bool isSlain, int wound, bool isPrisoner)> GetFallenCharacters(Army army, bool hasLost)
        {
            if (army.Commander != null && army.Commander.hasFallen)
                yield return (army.Commander.ID, army.Commander.IsSlain, army.Commander.Wound, army.Commander.IsPrisoner);

            var knights = army.Knights?.GetKnightsList() ?? new List<Knight>();
            // Knights who lead a men-at-arms unit are no longer in the list, so nobody has decided their fate yet.
            var leaders = army.Units.Select(x => x.KnightCommander).OfType<Knight>().Distinct().Except(knights).ToList();
            foreach (Knight leader in leaders.Where(x => x.HasFallen()))
            {
                var fate = leader.Health("", hasLost);
                leader.IsSlain = fate.isSlain;
                leader.IsPrisoner = fate.isCaptured;
            }
            foreach (Knight knight in knights.Concat(leaders).Where(x => x.HasFallen()))
                yield return (knight.GetID(), knight.IsSlain, knight.Wound, knight.IsPrisoner);
        }

        private static string CreateResultFile(List<(string name, string values)> calls)
        {
            var file = new StringBuilder();
            file.Append("widget = {\n\tname = \"cc_mp_result\"\n\tsize = { 1 1 }\n");
            for (int i = 0; i < calls.Count; i++)
            {
                if (i % CallsPerState == 0)
                {
                    if (i > 0) file.Append("\t}\n");
                    bool isLast = i + CallsPerState >= calls.Count;
                    file.Append($"\tstate = {{\n\t\tname = cc_mp_result_{i / CallsPerState + 1}\n");
                    if (i == 0) file.Append("\t\ttrigger_on_create = yes\n");
                    file.Append($"\t\tduration = 0.2\n\t\tnext = {(isLast ? "cc_mp_result_wait" : $"cc_mp_result_{i / CallsPerState + 2}")}\n");
                }
                var scopes = new[] { $"cc_battle={_battle}", $"cc_step={i + 1}" }
                    .Concat(calls[i].values.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    .Select(x => x.Split('='))
                    .Select(x => $".AddScope( '{x[0]}', MakeScopeValue( '(CFixedPoint){x[1]}' ) )");
                file.Append($"\t\ton_start = \"[GetScriptedGui( '{calls[i].name}' ).Execute( GuiScope.SetRoot( GetPlayer.MakeScope ){string.Concat(scopes)}.End )]\"\n");
            }
            file.Append("\t}\n");

            // The mod runs each step only once, so everything can be sent again until the battle is over.
            string isRunning = $"And( GetGlobalVariable( 'cc_mp_fighter' ).IsSet, EqualTo_CFixedPoint( GetGlobalVariable( 'cc_mp_battle' ).GetValue, '(CFixedPoint){_battle}' ) )";
            file.Append("\tstate = {\n\t\tname = cc_mp_result_wait\n\t\tduration = 1\n");
            file.Append($"\t\ton_finish = \"[PdxGuiTriggerAllAnimations( Select_CString( {isRunning}, 'cc_mp_result_again', 'cc_mp_result_applied' ) )]\"\n\t}}\n");
            file.Append("\tstate = {\n\t\tname = cc_mp_result_again\n\t\tduration = 5\n");
            file.Append($"\t\ton_finish = \"[PdxGuiTriggerAllAnimations( Select_CString( {isRunning}, 'cc_mp_result_1', 'cc_mp_result_applied' ) )]\"\n\t}}\n");
            file.Append($"\tstate = {{\n\t\tname = cc_mp_result_applied\n\t\tduration = 0.1\n\t\ton_start = \"[ExecuteConsoleCommand( 'cc_mp_applied:{_battle}' )]\"\n\t}}\n}}\n");
            return file.ToString();
        }

        private static bool IsResult(string content) => content.Contains("cc_mp_result_1");

        private static void RemoveResult()
        {
            if (File.Exists(EmptyResultCopy)) WriteResultFile(File.ReadAllBytes(EmptyResultCopy));
        }

        /// <summary>CK3 loads the file as soon as it changes, so it must never see half of it.</summary>
        private static void WriteResultFile(byte[] content)
        {
            string newFile = _resultPath + ".new";
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.WriteAllBytes(newFile, content);
                    File.Move(newFile, _resultPath, true);
                    return;
                }
                catch (Exception ex) when (attempt < 10 && ex is IOException or UnauthorizedAccessException)
                {
                    Program.Logger.Debug($"Could not write '{_resultPath}' (attempt {attempt}): {ex.Message}");
                    Thread.Sleep(200);
                }
            }
        }

        private static string ReadConsoleLog()
        {
            try
            {
                using (var stream = new FileStream(Properties.Settings.Default.VAR_log_ck3, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd();
            }
            catch (IOException)
            {
                return string.Empty; // CK3 is starting
            }
        }

        private static int Position(List<string> list, string id) => list.IndexOf(id) + 1;
    }
}
