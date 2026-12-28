---
permalink: crusader-wars/readme
title: README
type: note
---

![Crusader Conflicts Banner](images/crusader_conflicts_logo.png)
# What is Crusader Conflicts?
Crusader Conflicts revolutionizes the Crusader Kings 3 warfare experience by seamlessly integrating the epic, real-time battles of Total War: Attila. Lead your armies on the grand strategy map of CK3, then command them directly on the battlefields of Attila in massive, 1:1 scale conflicts.
This project builds upon the foundational concepts of the original open-source GPL3 licensed Crusader Wars mod, expanding and refining its vision for a new generation of players.

# Current features:
- **Epic & Tactical Siege and Field Battles** Lead your armies in epic sieges. Assault or defend castles and cities from CK3, now fully realized on the Total War battlefield.
- **Realistically Scaled Battles** Engage in massive, 1:1 scale battles from Crusader Kings 3 directly within Total War: Attila, experiencing every strategic and tactical detail.
- **Persistent Consequences** Battle outcomes are meticulously calculated, with every casualty accurately reflected in your Crusader Kings 3 save file, ensuring your decisions on the battlefield have lasting impact.
- **Dynamic Unit Rosters** Experience historically authentic warfare with unit rosters dynamically mapped from CK3 cultures, heritages, and Men-at-Arms to a curated collection of Total War: Attila mods, spanning the 8th to 15th centuries.
- **Unique Levy Compositions** Discover the distinct fighting styles of each culture and heritage through their unique levy compositions, ranging from infantry-heavy formations to cavalry-focused forces, making every battle feel unique.
- **Cultural Diversity on the Battlefield** Witness the rich cultural tapestry of Crusader Kings 3 reflected in Total War: Attila, as each regiment's origin culture influences its appearance and fighting style.
- **Commanders Matter** Your army's commander takes the field as a Total War general, with their noble rank, personal prowess, and martial skill directly influencing their unit's strength, experience, and the quality of defensive deployables.
- **Valiant Knights** Individual knights from your court are represented as powerful units, their prowess and martial skills directly enhancing their combat effectiveness. The overall knight effectiveness of their lord further boosts their unit's experience, with their cultural identity shaping their appearance.
- **Legendary Acclaimed Knights** Acclaimed Knights stand out with increased soldier counts and unique special abilities for their units, derived from their accolades and glory rank, turning the tide of battle.
- **Real Stakes, Real Danger** The consequences of battle extend beyond the field: generals and knights can be injured, captured, or even killed. Characters fighting with injuries will suffer penalties to their unit's strength, adding a layer of personal risk to every engagement.
- **Dynamic Terrain Generation** Battle maps in Total War: Attila are dynamically generated based on the Crusader Kings 3 terrain, ensuring defending armies always gain the strategic advantage of high ground in mountainous or hilly regions.
- **Historically Inspired Battlefields** Engage in battles on unique maps that reflect the special buildings present in the province where the conflict takes place, adding historical flavor to each encounter.
- **Atmospheric Weather Effects** The in-game month influences the battle's weather, creating an immersive seasonal atmosphere. Increased winter severity in CK3 translates to harsher winter conditions and effects on the Total War battlefield.
- **Seamless Integration** Launch Total War: Attila with the correct mods and battle setup at the press of a button. After the battle, the edited save file is automatically compressed and re-integrated into Crusader Kings 3 for lightning-fast loading.
- **Built-in Attila Mod Manager** Easily manage and enable/disable required and optional Total War: Attila mods directly from the Crusader Conflicts options menu.
- **Ambush Mechanics** Set up devastating ambushes with the new army window ambush stance toggle. When enabled, your armies gain a chance to ambush enemy forces, deploying on their flanks while the defender is caught in a vulnerable central column. AI commanders can also ambush you, with increased likelihood when outnumbered. Stationary armies gain a 3x ambush chance multiplier when attacked. Successful ambushes grant a battle advantage modifier to the winning commander and knights in CK3.

# macOS Setup (Experimental)
Crusader Conflicts now supports macOS via Wine or CrossOver. This feature is currently in experimental status.

### Accessing the Setup Wizard
1. Open the **Options** menu in the application.
2. Navigate to the **Operating System** tab.
3. Click the **Mac Setup** button to launch the configuration wizard.

### Configuration Steps
The wizard will guide you through the following steps:
1. **Detection**: Automatically identifies your macOS environment, Wine distribution (CrossOver, Homebrew, or WineHQ), Steam installation, and Total War: Attila path.
2. **Wine Prefix**: Allows you to reuse an existing CrossOver bottle or create a dedicated Wine prefix (`~/.crusader-conflicts-net-pfx`) for the application.
3. **.NET Framework**: Installs the required .NET Framework 4.7.2 into your prefix using `winetricks`.
4. **Mod Symlinking**: Creates symbolic links for your Steam Workshop mods to ensure they are correctly recognized by the game under Wine.
5. **Launcher Creation**: Generates a `start-mac.command` script. This script is used to launch the game with the correct environment variables and mod configurations.
6. **Steam Configuration**: Provides instructions for setting the correct launch options in Steam (`%command% used_mods_cc.txt`).

### Important Considerations
- **Gatekeeper**: macOS may quarantine the generated launcher script. If the script fails to run, you may need to remove the quarantine attribute by running the following command in Terminal:
  ```bash
  xattr -d com.apple.quarantine /path/to/start-mac.command
  ```
- **Testing on other systems**: For development or troubleshooting on non-macOS systems, you can force the Mac detection logic by setting the environment variable `CC_MAC=true`.
# Roadmap
Here you can see all our concepts, ideas, and plans for the mod.
[Join our Discord to see the roadmap and discuss the mod!](https://discord.gg/X64pMysa)
# -------------------How does it work?---------------------
If you want to code a mod like this, these are the major steps to achieve it:
## Crusader Kings 3 Data Output:
Crusader Conflicts retrieves data from Crusader Kings 3 through two primary methods: Console Commands and direct Save File parsing. A custom CK3 mod provides a button on the window_combat.gui. When activated, this button generates a save file and executes console commands that output crucial battle data, which the Crusader Conflicts application then reads from the console_history.txt file located in your Documents\Paradox Interactive\Crusader Kings III\ folder.

## Crusader Kings 3 Data Reading:
Crusader Conflicts primarily reads 80% of its data directly from the CK3 save file, with the remaining information extracted from the console_history.txt file.
On the Save File, it reads data from these sections (in order):
- combats
- traits_lookup
- armies
- units
- army_regiments
- regiments
- landed_titles
- counties
- mercenary_company_manager
- living
- accolades
- court_positions
- culture_manager

On the console_history.txt it gets this data, which is: 
- Year and Month
- Battle Name
- Left & Right Realm Names
- User Character ID and Culture ID
- Left & Right Main Participants Character ID and Culture ID
- Left & Right Commanders Character ID, Culture ID, Martial Value, Prowess Value, and Feudal Rank
- Left & Right Knights Character ID, Names and Prowess Value
- Knights Effectiveness
- Terrain Type
- Province ID
- Winter Severity
- Special Building in the Holding
- Left & Right Advantages Modifiers
- KEYWORD, for the app to detect a battle has started
```
Log.ClearAll
DateYear:936
DateMonth:12
BattleName:Battle of Zürich
T Your E TOOLTIP:GAME_CONCEPTrealm Realm: ONCLICK:TITLE982 TOOLTIP:LANDED_TITLE982 L Kingdom of Germany
T Enemy E TOOLTIP:GAME_CONCEPTrealm Realm: ONCLICK:TITLE7186 TOOLTIP:LANDED_TITLE7186 L Kingdom of Burgundy
PlayerCharacter_ID:12185
PlayerCharacter_Culture:36
LeftSide_Owner_ID:12185
LeftSide_Owner_Culture:36
RightSide_Owner_ID:10874
RightSide_Owner_Culture:37
---------Player Army---------
LeftSide_Commander_Culture:41
T Commander E TOOLTIP:GAME_CONCEPTadvantage Advantage: 23
Martial skill: positive_value 23
PlayerProwess:3
PlayerRank:3
ONCLICK:CHARACTER11796 TOOLTIP:CHARACTER11796 L high Margrave high Gero: 18 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER12148 TOOLTIP:CHARACTER12148 L high Lord-Mayor high Adam: 18 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER9936 TOOLTIP:CHARACTER9936 L high Duke high Dirk: 12 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER11292 TOOLTIP:CHARACTER11292 L high Count high Amadeus: 12 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER12452 TOOLTIP:CHARACTER12452 L high Prince high Heinrich: 9 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER19917 TOOLTIP:CHARACTER19917 L high Mayor high Eggerd: 9 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER12175 TOOLTIP:CHARACTER12175 L high Duke high Hermann: 8 E TOOLTIP:GAME_CONCEPTprowess Prowess
x
---------Enemy Army---------
RightSide_Commander_Culture:209
T Commander E TOOLTIP:GAME_CONCEPTadvantage Advantage: 17
Martial skill: positive_value 17
EnemyProwess:7
EnemyRank:3
ONCLICK:CHARACTER11822 TOOLTIP:CHARACTER11822 L high Count high Charles-Constantin: 19 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER12618 TOOLTIP:CHARACTER12618 L high Count high Heinrich: 13 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER11529 TOOLTIP:CHARACTER11529 L high Count high Rotbold: 9 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER12484 TOOLTIP:CHARACTER12484 L high Count high Conrad: 8 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER12485 TOOLTIP:CHARACTER12485 L high Count high Artôd: 7 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER20546 TOOLTIP:CHARACTER20546 L high Mayor high Dietmar: 7 E TOOLTIP:GAME_CONCEPTprowess Prowess
ONCLICK:CHARACTER25894 TOOLTIP:CHARACTER25894 L high Acfred: 7 E TOOLTIP:GAME_CONCEPTprowess Prowess
From Train Commanders: TOOLTIP:GAME_CONCEPTknight_i knight_iconP 3%
---------Completed---------
TOOLTIP:TERRAINplains L Plains
Region:Europe
ProvinceID:2051
Mild
Continental European
PlayerID:11230
EnemyID:12485
PlayerName:Count Meginhard II of Zutphen
EnemyName:Count Artôd of Lyon
SpecialBuilding:
---------Modifiers---------
T E TOOLTIP:GAME_CONCEPTadvantage Advantage: P 11 in your favor
Your damage is increased by V 22%

Our Advantage: positive_value 33indent_newline:3 
Commander E TOOLTIP:GAME_CONCEPTmartial_skill Martial Skill: positive_value 23indent_newline:3 
E TOOLTIP:GAME_CONCEPTcombat_roll Battle Roll: positive_value 10

Their Advantage: positive_value 22indent_newline:3 
Commander E TOOLTIP:GAME_CONCEPTmartial_skill Martial Skill: positive_value 17indent_newline:3 
E TOOLTIP:GAME_CONCEPTcombat_roll Battle Roll: positive_value 5
Keyword:CRUSADERWARS3
```

## Total War: Attila Data Input
Leveraging all collected data, Crusader Conflicts generates a historical battle .pack file for Total War: Attila, utilizing the Rusted PackFile Manager (RPFM). For those interested in the technical details, the process of inserting data into the .pack file is similar to the methods outlined in this tutorial, which guided the early development of this mod: https://www.twcenter.net/forums/showthread.php?815366-Scripted-Historical-Battles
This `.pack` file contains all the necessary information to recreate the CK3 battle in Attila, including unit rosters, army compositions, deployment positions, and custom scripts.

### Battle Execution and Result Processing
Once the battle pack is generated, the application launches Total War: Attila with a specific set of command-line arguments. This ensures that all required mods are enabled and that the game loads directly into the custom historical battle. While the player commands their forces on the battlefield, Crusader Conflicts monitors Attila's log files in the background, waiting for the battle to conclude.

### Applying Battle Outcomes to Crusader Kings 3
After the battle ends, the application parses the Attila log file to determine the outcome. It meticulously calculates casualties for every regiment, tracks kills for knights and commanders, and notes if any characters were killed or wounded. This data is then used to modify the original CK3 save file:
- **Regiment Strength:** The number of soldiers in each CK3 regiment is updated to reflect the exact casualties sustained in the Attila battle.
- **Character Fates:** If a commander or knight is killed, their character is marked as deceased in the save file. Wounds are also applied based on events and user-defined probabilities.
- **Combat Resolution:** The in-game combat in CK3 is resolved based on the Attila battle's outcome, determining the winner and loser.

Finally, the modified save file data is re-compressed into a new `.ck3` file and placed in your save games folder. The application then seamlessly returns you to Crusader Kings 3 to continue your campaign, with all the consequences of your tactical decisions on the battlefield now permanently reflected in the grand strategy layer.


# Localization Support

Crusader Conflicts now supports **11 languages** for a global user experience:

| Language | Code | Native Name | Flag |
|----------|------|-------------|------|
| English | `en` | English | 🇬🇧 |
| French | `fr` | Français | 🇫🇷 |
| German | `de` | Deutsch | 🇩🇪 |
| Japanese | `ja` | 日本語 | 🇯🇵 |
| Korean | `ko` | 한국어 | 🇰🇷 |
| Polish | `pl` | Polski | 🇵🇱 |
| Portuguese | `pt` | Português | 🇵🇹 |
| Russian | `ru` | Русский | 🇷🇺 |
| Turkish | `tr` | Türkçe | 🇹🇷 |
| Simplified Chinese | `zh-CN` | 简体中文 | 🇨🇳 |
| Spanish | `es` | Español | 🇪🇸 |

## How to Switch Languages

1. **Language Selector Dropdown**: On the main screen, locate the **language selector dropdown** in the bottom-right corner (next to the Discord link).
2. **Select Your Language**: Click the dropdown and choose your preferred language from the list. Each entry shows the flag and the language's native name.
3. **Instant Update**: The UI will immediately refresh with the selected language — no application restart required.

## Auto-Detection on First Launch

- On the **first launch**, Crusader Conflicts automatically detects your operating system's language.
- If your OS language is one of the 11 supported languages, it will be selected by default.
- If your OS language is not supported, English (`en`) is used as the fallback.

## Language Preference Persistence

- Your language selection is saved to `settings/Language.xml` in the application directory.
- The preference persists across application restarts.
- To reset to auto-detection, simply delete `settings/Language.xml` and restart the application.

## For Developers: Contributing Translations

### Resource File Structure

All UI strings are stored in `.resx` resource files:

- **Base English**: `CrusaderWars/client/Strings.resx` (278 keys)
- **Culture-specific**: `CrusaderWars/client/Strings.{culture}.resx` (e.g., `Strings.fr.resx`, `Strings.ja.resx`)

### Adding a New Language

1. Copy `Strings.resx` to `Strings.{new-culture}.resx`
2. Translate all `<value>` elements while keeping `<data name="...">` keys unchanged
3. Add the new culture to `LocalizationService.SupportedLanguages` in `CrusaderWars/client/LocalizationService.cs`
4. Add a flag icon (see below)
5. Rebuild: `dotnet build -clp:ErrorsOnly`

### Flag Icon Requirements

- **Location**: `CrusaderWars/Resources/flag_{code}.png` (e.g., `flag_fr.png`, `flag_zh-CN.png`)
- **Dimensions**: 24×16 pixels (3:2 aspect ratio)
- **Format**: PNG with transparency
- **Naming Convention**: `flag_{language-code}` matching the `FlagResource` property in `LocalizationService.LanguageInfo`
- **Build Integration**: Added as `ResXFileRef` in `Properties/Resources.resx` with strongly-typed `Bitmap` properties in `Properties/Resources.Designer.cs`

### Localization Patterns for Code

#### Using Localized Strings
```csharp
// Simple string
label.Text = LocalizationService.GetString("ReadyToStart");

// Formatted string with parameters
MessageBox.Show(LocalizationService.GetString("PreparingBattle", gameType), 
                LocalizationService.GetString("AppTitlePreparingBattle", gameType));
```

#### Implementing ILocalizableForm

For forms/user controls that need live language switching:

```csharp
public partial class MyForm : Form, ILocalizableForm
{
    public void ApplyLocalization()
    {
        // Update all labels, buttons, tooltips
        this.Text = LocalizationService.GetString("MyFormTitle");
        btnOK.Text = LocalizationService.GetString("OK");
        toolTip.SetToolTip(btnHelp, LocalizationService.GetString("TooltipHelp"));
        
        // Delegate to child controls if they implement ApplyLocalization()
        childControl?.ApplyLocalization();
    }
}
```

#### Designer-Controlled Controls

For controls initialized in `.Designer.cs`, use `ComponentResourceManager`:

```csharp
// In InitializeComponent()
resources.ApplyResources(this.myButton, "myButton");
// The .resx file must contain entries for myButton.Text, myButton.ToolTip, etc.
```

#### Main-Menu Button Images

The main-menu buttons (**Settings**, **Steam**, **Website**) use language-neutral images (no embedded English text) with localized text painted at runtime via `LocalizationService.GetString` in `MainFile.cs`. Text is drawn in the button's `Paint` event, so language switching updates button text immediately without a restart. Button images live in `CrusaderWars/Resources/` and are wired into `Properties/Resources.resx` + `Properties/Resources.Designer.cs`.

## Validation

- **Build Check**: `dotnet build -clp:ErrorsOnly` → must pass with 0 errors
- **Format Check**: `dotnet.exe format CrusaderWars.sln --verify-no-change` → must pass
- **Visual Verification**: Screenshots captured for all 11 languages across all UI screens (main, options tabs, mod manager, game paths, playthroughs)
- **Vision Agent Confirmation**: Two independent vision-agent confirmations per language verifying:
  - `text_correct`: No raw key names visible
  - `flag_icon`: Real PNG flags rendering (not placeholder chips)
  - `no_truncation`: Labels fit within bounds
  - `ui_layout`: No overlap/overcrowding

## Current Status

✅ **All 11 languages fully implemented and validated** (as of 2026-12-14)
✅ **278/278 keys** populated in all culture files
✅ **Build verified**: 0 errors, format pass
✅ **Screenshot matrix**: Complete for all languages and screens
✅ **Vision verification**: Double-confirmed per language

---

*For questions or translation contributions, join our [Discord](https://discord.gg/X64pMysa) or visit the [GitHub repository](https://github.com/szmania/Crusader-Wars).*