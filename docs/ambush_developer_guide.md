# Crusader Conflicts - Ambush Feature Developer Guide

This document provides technical documentation for the ambush mechanic implementation (CC-171) in the Crusader Conflicts mod and application.

---

## 1. Overview

The ambush feature adds a new tactical layer to battles in Crusader Conflicts:

- **Player ambush stance**: Toggleable button in the army window that enables the player's army to attempt ambushes
- **AI ambush behavior**: AI armies can ambush based on configurable percentages, with increased chance when outnumbered
- **Stationary defender bonus**: 3x ambush chance multiplier when one side was stationary (not moving) when attacked
- **Battle type identification**: `BattleType:AMBUSH` appears in console logs when an ambush occurs
- **Special deployment zones**: Ambusher gets two flank zones, ambushee gets a single middle column zone
- **CK3 battle modifier**: `cc_ambush_advantage_modifier` grants +5 advantage to the winning ambusher's commander and knights

---

## 2. Architecture

### 2.1 Core Components

| Component | File | Responsibility |
|-----------|------|----------------|
| **AmbushResolver** | `CrusaderWars/twbattle/AmbushResolver.cs` | Pure, unit-testable ambush resolution logic |
| **BattleState** | `CrusaderWars/twbattle/BattleState.cs` | Runtime state tracking (ambush side, stance, stationary side) |
| **DataSearch** | `CrusaderWars/data/ck3_log/DataSearch.cs` | Parses ambush markers from CK3 log |
| **Deployments** | `CrusaderWars/terrain/Deployments.cs` | Generates ambush-specific deployment zones |
| **BattleProcessor** | `CrusaderWars/twbattle/BattleProcessor.cs` | Orchestrates ambush resolution during battle processing |

### 2.2 Data Flow

```
CK3 Game (window_army.gui: toggle_ambush_stance)
    → VariableSystem: cc_ambush_stance (true/false)
    → window_combat.gui: Logs AmbushStance:true|false + StationarySide:player|ai|none
    → DataSearch.IdentifyAmbushMarkers() parses log
    → BattleState.AmbushStanceEnabled + StationarySide set
    → BattleProcessor.ResolveAmbush() called
    → AmbushResolver.Resolve() determines ambush side
    → BattleState.AmbushSide + AmbushAmbusherCombatSide set
    → Deployments.beta_SetAmbushDeployment() generates zones
    → BattleResult.EditAmbushFlags() writes cc_ambush_flag to living.txt
    → CK3 on_action (cc_battle_outcomes.txt) applies cc_ambush_advantage_modifier
```

---

## 3. AmbushResolver API

### 3.1 Enums

```csharp
namespace CrusaderWars.twbattle
{
    public enum AmbushSide
    {
        None,      // No ambush this battle
        Player,    // Player ambushed AI
        Ai         // AI ambushed player
    }
}
```

### 3.2 Constants

```csharp
public static class AmbushResolver
{
    // Base 5% chance for both sides
    public const double DefaultPlayerChance = 0.05;
    public const double DefaultAiChance = 0.05;
    
    // 15% when AI army is smaller than player army
    public const double AiSmallerArmyChance = 0.15;
    
    // 3x multiplier for stationary defender
    public const double StationaryMultiplier = 3.0;
}
```

### 3.3 AmbushOutcome Struct

```csharp
public readonly struct AmbushOutcome
{
    public AmbushSide Side { get; }           // Which side ambushed
    public double EffectiveChance { get; }    // Chance used for the roll (for logging)
    public bool StationaryApplied { get; }    // Whether 3x multiplier was applied
    
    public bool IsAmbush => Side != AmbushSide.None;
    
    public AmbushOutcome(AmbushSide side, double effectiveChance, bool stationaryApplied)
}
```

### 3.4 GetEffectivePlayerChance

```csharp
/// <summary>
/// Player ambush chance after stationary multiplier.
/// Only applies when player has ambush stance enabled.
/// </summary>
/// <param name="aiSideStationary">AI defender was stationary when attacked</param>
/// <param name="playerChance">Base player chance (default 5%)</param>
/// <returns>Effective chance clamped to 1.0</returns>
public static double GetEffectivePlayerChance(bool aiSideStationary, double playerChance = DefaultPlayerChance)
```

**Logic**:
- If `aiSideStationary` is true, multiplies `playerChance` by 3.0
- Returns `Math.Min(chance, 1.0)`

### 3.5 GetEffectiveAiChance

```csharp
/// <summary>
/// AI ambush chance: 15% when AI army smaller than player, else 5%.
/// Then multiplied by 3 when player defender was stationary.
/// </summary>
/// <param name="playerSoldiers">Total player soldiers</param>
/// <param name="aiSoldiers">Total AI soldiers</param>
/// <param name="playerSideStationary">Player defender was stationary</param>
/// <param name="aiChance">Base AI chance (default 5%)</param>
/// <returns>Effective chance clamped to 1.0</returns>
public static double GetEffectiveAiChance(int playerSoldiers, int aiSoldiers, bool playerSideStationary, double aiChance = DefaultAiChance)
```

**Logic**:
- If `aiSoldiers < playerSoldiers`, uses `AiSmallerArmyChance` (15%)
- Otherwise uses `aiChance` (default 5%)
- If `playerSideStationary` is true, multiplies by 3.0
- Returns `Math.Min(chance, 1.0)`

### 3.6 Resolve (Main Entry Point)

```csharp
/// <summary>
/// Resolves whether an ambush occurs and which side is the ambusher.
/// Player can only ambush with stance enabled; AI needs no stance.
/// When both rolls succeed, player takes the ambush (mutual exclusion).
/// </summary>
/// <param name="playerSoldiers">Total soldiers on player's side</param>
/// <param name="aiSoldiers">Total soldiers on AI's side</param>
/// <param name="playerHasAmbushStance">Army-window ambush stance toggle state</param>
/// <param name="playerSideStationary">Player's side was stationary defender when attacked</param>
/// <param name="aiSideStationary">AI's side was stationary defender when attacked</param>
/// <param name="playerChance">Base player ambush chance (0-1)</param>
/// <param name="aiChance">Base AI ambush chance (0-1)</param>
/// <param name="random">Optional RNG for deterministic tests</param>
/// <returns>AmbushOutcome with side, effective chance, and stationary flag</returns>
public static AmbushOutcome Resolve(
    int playerSoldiers,
    int aiSoldiers,
    bool playerHasAmbushStance,
    bool playerSideStationary,
    bool aiSideStationary,
    double playerChance = DefaultPlayerChance,
    double aiChance = DefaultAiChance,
    Random? random = null)
```

**Resolution Order**:
1. Validates both sides have > 0 soldiers
2. Calculates effective player chance (0 if no stance, else `GetEffectivePlayerChance`)
3. Calculates effective AI chance via `GetEffectiveAiChance`
4. **Player rolls first**: If player chance > 0 and roll succeeds → `AmbushSide.Player`
5. **AI rolls second**: If AI roll succeeds → `AmbushSide.Ai`
6. Otherwise → `AmbushSide.None`

**Mutual Exclusion**: Player wins ties - if both rolls would succeed, player gets the ambush.

### 3.7 DescribeSide

```csharp
/// <summary>
/// Side identification line for battle logs.
/// </summary>
/// <returns>"[AMBUSH] Player ambushed AI army" or "[AMBUSH] AI ambushed player army"</returns>
public static string DescribeSide(AmbushSide side)
```

---

## 4. BattleState Ambush Properties

Located in `CrusaderWars/twbattle/BattleState.cs`:

```csharp
public static class BattleState
{
    // Set by DataSearch.IdentifyAmbushMarkers() from CK3 log
    public static bool AmbushStanceEnabled { get; set; }
    public static string StationarySide { get; set; } // "player", "ai", or null
    
    // Set by BattleProcessor.ResolveAmbush()
    public static AmbushSide AmbushSide { get; set; }
    public static bool AmbushResolved { get; set; }
    public static string AmbushAmbusherCombatSide { get; set; } // "attacker" or "defender"
    public static bool AmbushDeploymentApplied { get; set; }
    
    // Reset in ClearBattleState()
    public static void ClearBattleState()
    {
        AmbushStanceEnabled = false;
        StationarySide = null;
        AmbushSide = AmbushSide.None;
        AmbushResolved = false;
        AmbushAmbusherCombatSide = null;
        AmbushDeploymentApplied = false;
        // ...
    }
}
```

### Property Descriptions

| Property | Set By | Description |
|----------|--------|-------------|
| `AmbushStanceEnabled` | `DataSearch.IdentifyAmbushMarkers()` | Whether `AmbushStance:true` found in log |
| `StationarySide` | `DataSearch.IdentifyAmbushMarkers()` | `"player"`, `"ai"`, or `null` (none) |
| `AmbushSide` | `BattleProcessor.ResolveAmbush()` | `None`, `Player`, or `Ai` |
| `AmbushResolved` | `BattleProcessor.ResolveAmbush()` | Guard to prevent re-resolution during autofix |
| `AmbushAmbusherCombatSide` | `BattleProcessor.ResolveAmbush()` | Combat side (`"attacker"`/`"defender"`) of ambusher |
| `AmbushDeploymentApplied` | `BattleFile.BETA_CreateBattle()` | Whether ambush deployment zones were generated |

---

## 5. DataSearch.IdentifyAmbushMarkers

Located in `CrusaderWars/data/ck3_log/DataSearch.cs`:

```csharp
private static void IdentifyAmbushMarkers(string log)
{
    // Ambush stance toggle from army window
    twbattle.BattleState.AmbushStanceEnabled = log.Contains("AmbushStance:true");

    // Stationary defender marker (optional - absent means no bonus)
    if (log.Contains("StationarySide:player"))
        twbattle.BattleState.StationarySide = "player";
    else if (log.Contains("StationarySide:ai"))
        twbattle.BattleState.StationarySide = "ai";
    else
        twbattle.BattleState.StationarySide = null;

    Program.Logger.Debug($"Ambush markers parsed: stance={...}, stationarySide={...}.");
}
```

### Called From
- `DataSearch.Search()` - Called once per battle after `IdentifyBattleType()`

### Log Markers Source
Markers are emitted by `ck3_mods/crusader_conflicts/gui/window_combat.gui` in the **Play_Battle button chains** (control1, control2, control3, control4):

```gui
state = { name = "log_ambush_stance" ... on_finish = "[ExecuteConsoleCommand(Select_CString(GetVariableSystem.Exists('cc_ambush_stance'), 'AmbushStance:true', 'AmbushStance:false'))]" }
state = { name = "log_stationary_side" ... on_finish = "[ExecuteConsoleCommand(Select_CString(...))]" }
```

**Chain Order**: `log_keyword` (BattleType:BATTLE) → `log_ambush_stance` → `log_stationary_side` → `save_game`

---

## 6. Ambush Deployment Zones

### 6.1 Deployment Generation

`Deployments.beta_SetAmbushDeployment(total_soldiers, AmbushSide ambusherSide)` in `CrusaderWars/terrain/Deployments.cs`:

**Ambusher Side** (2 flank zones):
- Left zone: center `(-playable_boundary * 0.5f, 0f)`, width `~playable_boundary * 0.45f`, height `(playable_boundary - 100f) * 2f`
- Right zone: center `(+playable_boundary * 0.5f, 0f)`, same dimensions
- Direction: `"W"` (anchors to left side)
- Two `<deployment_area>` blocks emitted for the ambusher's army

**Ambushee Side** (1 middle column zone):
- Center: `(0f, 0f)`, width `~250m`, height `(playable_boundary - 100f) * 2f`
- Direction: `"E"` (column formation via `UnitsDeploymentsPosition`)
- One `<deployment_area>` block

### 6.2 Integration Point

In `BattleFile.BETA_CreateBattle()` (land-battle branch):

```csharp
if (BattleState.AmbushSide != AmbushSide.None && !BattleState.IsSiegeBattle)
    Deployments.beta_SetAmbushDeployment(total_soldiers, BattleState.AmbushSide);
else
    Deployments.beta_SetSidesDirections(total_soldiers, battleMap, shouldRotateDeployment);
```

### 6.3 Zone Registration

Zones registered in per-direction map consumed by `UnitsDeploymentsPosition` for unit clamping. Cleared by `beta_SetSidesDirections()` and `beta_SetSiegeDeployment()`.

---

## 7. CK3 Mod Integration

### 7.1 Ambush Flag Writing

`BattleResult.EditAmbushFlags()` in `CrusaderWars/data/battle_results/BattleResult.cs`:

- Called from `BattleProcessor.ProcessBattle()` after `EditLivingFile()`
- Writes `cc_ambush_flag` variable into ambusher side's commander/knight character blocks in `living.txt`
- Format: `alive_data={ variables={ data={ { flag=cc_ambush_flag data={} } } } }`
- Guarded by `BattleState.AmbushSide != AmbushSide.None`

### 7.2 On-Action Trigger

In `ck3_mods/crusader_conflicts/common/on_action/cc_battle_outcomes.txt`:

```txt
# Winner block (cc_battle_outcome_winner)
if = {
    limit = {
        side_commander = { has_variable = cc_ambush_flag }
    }
    side_commander ?= {
        add_character_modifier = { modifier = cc_ambush_advantage_modifier years = 2 }
        remove_variable = cc_ambush_flag
    }
    every_side_knight ?= {
        add_character_modifier = { modifier = cc_ambush_advantage_modifier years = 2 }
        remove_variable = cc_ambush_flag
    }
}

# Loser cleanup (cc_battle_outcome_loser) - prevents stale flags
side_commander ?= { remove_variable = cc_ambush_flag }
every_side_knight ?= { remove_variable = cc_ambush_flag }
```

### 7.3 Modifier Definition

In `ck3_mods/crusader_conflicts/common/modifiers/cc_battle_outcome_modifiers.txt`:

```txt
cc_ambush_advantage_modifier = {
    icon = martial_positive
    advantage = 5
}
```

### 7.4 Localization

- `game_concept_cc_ambush_advantage` + `_desc` in all 9 main loc files
- `cc_ambush_advantage` display-name in all 9 replace loc files (18 files total)
- Uses existing `advantage_leading.dds` texture

---

## 8. Configuration Options

See [Configuration Documentation](#10-configuration-documentation) for `AmbushPlayerChance` and `AmbushAiChance`.

---

## 9. Testing Guide

### 9.1 Unit Tests (Assert Harness)

Run the assert harness at `D:\Temp\cc171_harness` (external):

```bash
# 18 checks passed including:
# - Base 5% chance for both sides
# - AI smaller army: 15%
# - Stationary x3 multiplier (15%/45%)
# - No player ambush without stance
# - Mutual exclusion: player wins ties
# - Deterministic forced outcomes
# - Zero/negative soldiers edge cases
# - Exact side-line strings
# - 5% rate sanity over 20000 trials (observed 4.98%)
```

### 9.2 XML Verification Harness

Against real assembly at `D:\Temp\cc171_xmlcheck`:

```bash
# 40/40 checks passed:
# - Ambusher emits exactly 2 <deployment_area> blocks
# - Ambushee emits 1 block
# - Directions W/E
# - Zone registration correct
# - Across Medium/Big/Huge/Dynamic
# - Both AmbushSide.Player and AmbushSide.Ai
# - Autofix Huge override -> 1800m zone height
# - Non-ambush path clears state
```

### 9.3 In-Game Verification Checklist

- [ ] Ambush stance button appears in army window and toggles `cc_ambush_stance`
- [ ] `AmbushStance:true|false` appears in console_history.txt after Play Battle
- [ ] `StationarySide:player|ai|none` appears in log
- [ ] `BattleType:AMBUSH` (or `[AMBUSH]` log lines) when ambush occurs
- [ ] Generated `tut_battle.xml` has 2 `<deployment_area>` for ambusher, 1 for ambushee
- [ ] `cc_ambush_advantage_modifier` applied to winning ambusher's commander/knights in CK3
- [ ] Advantage tooltip shows +5 for ambusher
- [ ] CC Options: `AmbushPlayerChance`/`AmbushAiChance` controls (0%/5%/10%/20%) work

---

## 10. Configuration Documentation

### 10.1 AmbushPlayerChance

| Property | Value |
|----------|-------|
| **Key** | `AmbushPlayerChance` |
| **Storage** | `GetVariableSystem` (persisted in save/options) |
| **Default** | `5` (5%) |
| **Valid Values** | `0`, `5`, `10`, `20` (percent) |
| **UI Control** | `cc_options.gui` → `vbox_component_entry` with 4 button options |
| **Read By** | `BattleProcessor.ReadAmbushChanceOptions()` → `AmbushResolver.Resolve()` |

**UI Structure** (`ck3_mods/crusader_conflicts/gui/custom_gui/cc_options.gui`):
```gui
vbox_component_entry = {
    name = "ambush_player_chance"
    text = "cc_op_ambush_player_head"
    desc = "cc_op_ambush_player_desc"
    icon = "gfx/interface/icons/icon_ambush.dds"
    button_standard = { text = "0%"  onclick = "[ExecuteConsoleCommand(Concatenate('AmbushPlayerChance:', '0'))]" ... }
    button_standard = { text = "5%"  onclick = "[ExecuteConsoleCommand(Concatenate('AmbushPlayerChance:', '5'))]" ... }
    button_standard = { text = "10%" onclick = "[ExecuteConsoleCommand(Concatenate('AmbushPlayerChance:', '10'))]" ... }
    button_standard = { text = "20%" onclick = "[ExecuteConsoleCommand(Concatenate('AmbushPlayerChance:', '20'))]" ... }
}
```

**C# Read Logic** (`BattleProcessor.ReadAmbushChanceOptions()`):
```csharp
static double ParsePercent(string? raw, double fallback)
{
    if (raw != null && int.TryParse(raw.Trim('%'), out int value))
        return Math.Clamp(value, 0, 100) / 100.0;
    return fallback;
}

client.ModOptions.optionsValuesCollection.TryGetValue("AmbushPlayerChance", out string? playerRaw);
return ParsePercent(playerRaw, AmbushResolver.DefaultPlayerChance); // 0.05
```

### 10.2 AmbushAiChance

| Property | Value |
|----------|-------|
| **Key** | `AmbushAiChance` |
| **Storage** | `GetVariableSystem` (persisted in save/options) |
| **Default** | `5` (5%) |
| **Valid Values** | `0`, `5`, `10`, `20` (percent) |
| **UI Control** | `cc_options.gui` → identical structure to player chance |
| **Read By** | `BattleProcessor.ReadAmbushChanceOptions()` → `AmbushResolver.Resolve()` |

**Note**: The AI chance is further modified at runtime:
- If AI army < Player army → uses 15% (AiSmallerArmyChance) instead of configured value
- This is intentional design: AI gets a tactical bonus when outnumbered

### 10.3 cc_ambush_stance (Player Toggle)

| Property | Value |
|----------|-------|
| **Key** | `cc_ambush_stance` |
| **Storage** | `GetVariableSystem.Toggle('cc_ambush_stance')` |
| **Default** | `false` (disabled) |
| **UI Control** | `window_army.gui` → `button_checkbox_label` with `toggle_ambush_stance` |
| **Logged As** | `AmbushStance:true` or `AmbushStance:false` |

---

## 11. Localization Keys

| Key | File | Description |
|-----|------|-------------|
| `cc_op_ambush_player_head` | `cc_l_english.yml` | "Player Ambush Chance" |
| `cc_op_ambush_player_desc` | `cc_l_english.yml` | "Base chance for player ambushes when stance is enabled..." |
| `cc_op_ambush_ai_head` | `cc_l_english.yml` | "AI Ambush Chance" |
| `cc_op_ambush_ai_desc` | `cc_l_english.yml` | "Base chance for AI ambushes..." |
| `cc_ambush_stance_button` | `cc_l_english.yml` | "Ambush Stance" |
| `cc_ambush_stance_tooltip` | `cc_l_english.yml` | "When enabled, your armies may attempt to ambush..." |
| `game_concept_cc_ambush_advantage` | `game_concepts/...` | "Ambush Advantage" |
| `game_concept_cc_ambush_advantage_desc` | `game_concepts/...` | Detailed tooltip for the advantage |
| `cc_ambush_advantage` | `replace/cc_l_english.yml` | Display name for modifier (+5 advantage) |

All keys replicated across 9 supported languages.

---

## 12. Common Issues & Troubleshooting

### 12.1 Ambush Never Triggers

**Check**:
1. Player has ambush stance enabled in army window
2. `AmbushStance:true` appears in console_history.txt
3. Player chance > 0 (check `AmbushPlayerChance` option)

### 12.2 StationarySide Always `none`

**Known Caveat**: At Play-Battle click time, both armies are pinned in combat. If CK3 clears `IsMoving` on combat entry, the marker always reads `none` and the x3 multiplier stays inert (safe failure - C# treats absent/none as no bonus).

**Fallback**: Detect movement from gamestate save file or capture pre-battle movement in army window.

### 12.3 Two `<deployment_area>` Blocks Not Working

**Blocker**: No existing battle file in repo has two blocks in one `<army>`. Engine may ignore the second block.

**Fallback**: Emit single wide ambusher zone, keep defender column.

### 12.4 Stale Flags

**Fixed**: `cc_battle_outcome_loser` now includes cleanup: `remove_variable = cc_ambush_flag` for both side_commander and every_side_knight. Removing an unset variable is a safe no-op.

---

## 13. File Reference Summary

| File | Purpose |
|------|---------|
| `CrusaderWars/twbattle/AmbushResolver.cs` | Core resolution logic (pure, testable) |
| `CrusaderWars/twbattle/BattleState.cs` | Runtime ambush state tracking |
| `CrusaderWars/twbattle/BattleProcessor.cs` | `ResolveAmbush()`, `ReadAmbushChanceOptions()`, `EditAmbushFlags()` |
| `CrusaderWars/data/ck3_log/DataSearch.cs` | `IdentifyAmbushMarkers()` log parsing |
| `CrusaderWars/terrain/Deployments.cs` | `beta_SetAmbushDeployment()` zone generation |
| `CrusaderWars/twbattle/BattleFile.cs` | Ambush branch in `BETA_CreateBattle()` |
| `CrusaderWars/data/battle_results/BattleResult.cs` | `EditAmbushFlags()` writes to living.txt |
| `ck3_mods/crusader_conflicts/gui/window_army.gui` | `toggle_ambush_stance` button |
| `ck3_mods/crusader_conflicts/gui/window_combat.gui` | Log marker emission (4 button chains) |
| `ck3_mods/crusader_conflicts/gui/custom_gui/cc_options.gui` | Ambush chance option controls |
| `ck3_mods/crusader_conflicts/common/on_action/cc_battle_outcomes.txt` | CK3 on_action trigger |
| `ck3_mods/crusader_conflicts/common/modifiers/cc_battle_outcome_modifiers.txt` | Modifier definition |
| `ck3_mods/crusader_conflicts/localization/...` | 18 localization files |

---

*Generated for CC-171 Ambush Feature Implementation*