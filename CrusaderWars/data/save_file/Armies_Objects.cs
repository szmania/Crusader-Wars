using CrusaderWars.armies.commander_traits;
using CrusaderWars.armies;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CrusaderWars.unit_mapper;
using System.Xml;
using CrusaderWars.client; // Added for Program.Logger

namespace CrusaderWars.data.save_file
{
    public static class Print
    {
        public static void PrintArmiesData(List<Army> armies)
        {
            int armyRegimentsTotal = 0;
            int regimentsTotal = 0;
            foreach (var i in armies)
            {
                Program.Logger.Debug($"#Army - {i.ID} | {i.CombatSide} | Commander {i.CommanderID}");
                Program.Logger.Debug("------------------------------------------------------------");
                foreach (var x in i.ArmyRegiments)
                {
                    if (x.Type == RegimentType.Knight)
                    {
                        Program.Logger.Debug($"##Army Regiment - {x.ID} |{x.Type} | Character ID {x.MAA_Name}");
                    }
                    else
                    {
                        Program.Logger.Debug($"##Army Regiment - {x.ID} |{x.Type} | {x.MAA_Name}");
                        armyRegimentsTotal += x.CurrentNum;
                    }

                    foreach (var t in x.Regiments)
                    {
                        if (!t.isMercenary())
                        {
                            if (t.Culture is null)
                            {
                                Program.Logger.Debug($"## ## Chunk Regiment: {t.ID} | Owner: {t.Owner} |Index: {t.Index} | Origin: {t.Origin} | Soldiers: {ModOptions.FullArmies(t)} | County Key: {t.GetCountyKey()} | Culture ID: null");
                                regimentsTotal += int.TryParse(t.CurrentNum, out int currentNum) ? currentNum : 0;
                            }
                            else
                            {
                                Program.Logger.Debug($"## ## Chunk Regiment: {t.ID} | Owner: {t.Owner} | Index: {t.Index} | Origin: {t.Origin} | Soldiers: {ModOptions.FullArmies(t)} | County Key: {t.GetCountyKey()} | Culture: {t.Culture.GetCultureName()} | Heritage: {t.Culture.GetHeritageName()}");
                                regimentsTotal += int.TryParse(t.CurrentNum, out int currentNum) ? currentNum : 0;
                            }
                        }
                        else
                        {
                            ///Program.Logger.Debug($"## ## Mercenary Chunk Regiment: {t.ID} | Owner: {t.Owner} | Index: {t.Index} | Origin: {t.Origin} | Soldiers: {t.CurrentNum} | County Key: {t.GetCountyKey()} | Culture: {t.Culture?.GetCultureName() ?? "null"} | Heritage: {t.Culture?.GetHeritageName() ?? "null"}"); // Applied null-conditional and null-coalescing
                            Program.Logger.Debug($"## ## Mercenary Chunk Regiment: {t.ID} | Owner: {t.Owner} | Index: {t.Index} | Origin: {t.Origin} | Soldiers: {ModOptions.FullArmies(t)} | County Key: {t.GetCountyKey()} | Culture: {t.Culture?.GetCultureName() ?? "null"} | Heritage: {t.Culture?.GetHeritageName() ?? "null"}"); // Applied null-conditional and null-coalescing
                            regimentsTotal += int.TryParse(t.CurrentNum, out int currentNum) ? currentNum : 0;
                        }

                    }

                }
                Program.Logger.Debug("\n");
            }

            Program.Logger.Debug("\n");
            Program.Logger.Debug($"ARMY REGIMENTS TOTAL FOUND: {armyRegimentsTotal}\n" +
                              $"REGIMENTS TOTAL FOUND: {regimentsTotal}\n");
            Program.Logger.Debug("\n");
            Program.Logger.Debug("\n");

        }
    }


    public class Unit
    {

        string Name { get; set; }
        RegimentType Type { get; set; }
        public string AttilaUnitKey { get; set; } = string.Empty;
        Culture? UnitCulture { get; set; }
        Owner? Owner { get; set; }
        bool IsMercenaryBool { get; set; }
        int Soldiers { get; set; }
        private int OriginalSoldiers { get; set; }
        string AttilaKey { get; set; }
        public string OriginalAttilaKey { get; set; } = string.Empty; // The natural mapped key before any manual replacement
        string AttilaFaction { get; set; }
        int Max { get; set; }
        string LocName { get; set; }
        public int CharacterRank { get; private set; }
        public int GarrisonLevel { get; private set; } // NEW: For Garrison units
        private bool IsSiegeWeapon { get; set; }
        private bool IsSiegeEnginePerUnitBool { get; set; }
        private int NumGuns { get; set; }
        private bool IsPlayerUnitBool { get; set; }
        public Knight? KnightCommander { get; set; }
        public string? CharacterID { get; private set; }
        public int UniqueID { get; private set; }
        private static int _nextUniqueID = 1;


        public Unit(string regiment_name, int soldiers, Culture? culture_obj, RegimentType type, int garrisonLevel = 0)
        {
            Name = regiment_name;
            UnitCulture = culture_obj;
            Soldiers = soldiers;
            OriginalSoldiers = soldiers;
            Type = type;
            AttilaKey = string.Empty; // Initialize
            OriginalAttilaKey = string.Empty; // Initialize - the natural mapped key before any manual replacement
            AttilaFaction = string.Empty; // Initialize
            LocName = string.Empty; // Initialize
            CharacterRank = 0;
            GarrisonLevel = garrisonLevel; // NEW: Set garrison level
            IsSiegeWeapon = false;
            IsSiegeEnginePerUnitBool = false;
            NumGuns = 1;
            KnightCommander = null;
            CharacterID = null;
            UniqueID = _nextUniqueID++;
        }

        public Unit(string regiment_name, int soldiers, Culture? culture_obj, RegimentType type, bool is_merc, int garrisonLevel = 0)
        {
            Name = regiment_name;
            UnitCulture = culture_obj;
            Soldiers = soldiers;
            OriginalSoldiers = soldiers;
            Type = type;
            IsMercenaryBool = is_merc;
            AttilaKey = string.Empty; // Initialize
            OriginalAttilaKey = string.Empty; // Initialize - the natural mapped key before any manual replacement
            AttilaFaction = string.Empty; // Initialize
            LocName = string.Empty; // Initialize
            CharacterRank = 0;
            GarrisonLevel = garrisonLevel; // NEW: Set garrison level
            IsSiegeWeapon = false;
            IsSiegeEnginePerUnitBool = false;
            NumGuns = 1;
            KnightCommander = null;
            CharacterID = null;
            UniqueID = _nextUniqueID++;
        }
        public Unit(string regiment_name, int soldiers, Culture? culture_obj, RegimentType type, bool is_merc, Owner? owner, int garrisonLevel = 0)
        {
            Name = regiment_name;
            UnitCulture = culture_obj;
            Soldiers = soldiers;
            OriginalSoldiers = soldiers;
            Type = type;
            IsMercenaryBool = is_merc;
            Owner = owner;
            AttilaKey = string.Empty; // Initialize
            OriginalAttilaKey = string.Empty; // Initialize - the natural mapped key before any manual replacement
            AttilaFaction = string.Empty; // Initialize
            LocName = string.Empty; // Initialize
            CharacterRank = 0;
            GarrisonLevel = garrisonLevel; // NEW: Set garrison level
            IsSiegeWeapon = false;
            IsSiegeEnginePerUnitBool = false;
            NumGuns = 1;
            KnightCommander = null;
            CharacterID = null;
            UniqueID = _nextUniqueID++;
        }




        public void SetAttilaFaction(string a) { AttilaFaction = a; }
        public void SetUnitKey(string unit_key) { AttilaKey = unit_key; }
        public void SetOriginalAttilaKey(string unit_key) { OriginalAttilaKey = unit_key; }
        public void ChangeName(string y) { Name = y; }
        public void ChangeSoldiers(int y) { Soldiers = y; }
        public void AddSoldiers(int soldiers) { Soldiers += soldiers; }
        public void SetSoldiers(int soldiers) { Soldiers = soldiers; }
        public void SetMax(int i) { Max = i; }
        public void SetLocName(string t) { LocName = t; }
        public void ChangeCulture(Culture culture) { UnitCulture = culture; }
        public void SetCharacterRank(int rank) { CharacterRank = rank; }
        public void SetGarrisonLevel(int level) { GarrisonLevel = level; } // NEW: Method to set garrison level
        public void SetIsSiege(bool isSiege) { IsSiegeWeapon = isSiege; }
        public void SetIsSiegeEnginePerUnit(bool isPerUnit) { IsSiegeEnginePerUnitBool = isPerUnit; }
        public void SetNumGuns(int numGuns) { NumGuns = numGuns; }
        public void SetIsPlayer(bool isPlayer) { IsPlayerUnitBool = isPlayer; }
        public void SetCharacterID(string id) { CharacterID = id; }


        public static void ResetUniqueIDCounter()
        {
            _nextUniqueID = 1;
            Program.Logger.Debug("Unit UniqueID counter has been reset.");
        }


        public int GetMax() { return Max; }
        public string GetAttilaFaction() { return AttilaFaction; }
        public string GetAttilaUnitKey() { return AttilaKey; }
        public Owner? GetOwner() { return Owner; }
        public string GetName() { return Name; }
        public Culture? GetObjCulture()
        {

            return UnitCulture;
        }
        public string GetCulture()
        {
            if (UnitCulture == null)
            {
                return "not_found";
            }

            return UnitCulture.GetCultureName();
        }
        public string GetHeritage()
        {
            if (UnitCulture == null)
                return "not_found";
            return UnitCulture.GetHeritageName();
        }
        public int GetSoldiers() { return Soldiers; }
        public int GetOriginalSoldiers() { return OriginalSoldiers; }
        public bool IsMerc() { return IsMercenaryBool; }
        public RegimentType GetRegimentType() { return Type; }
        public string GetLocName() { return LocName; }
        public bool IsSiege() { return IsSiegeWeapon; }
        public bool IsSiegeEnginePerUnit() { return IsSiegeEnginePerUnitBool; }
        public int GetNumGuns() { return NumGuns; }
        public bool IsPlayer() { return IsPlayerUnitBool; }
        public string? GetCharacterID() { return CharacterID; }

    }

    public enum RegimentType
    {
        Commander,
        MenAtArms,
        Levy,
        Knight,
        Garrison // Added Garrison regiment type
    };

    public class ArmyRegiment
    {
        public string ID { get; private set; }
        public RegimentType Type { get; private set; }
        public string MAA_Name { get; private set; }
        public List<Regiment> Regiments { get; private set; }
        public int CurrentNum { get; set; }
        public int StartingNum { get; set; }
        public int Max { get; private set; }


        public ArmyRegiment(string id)
        {
            ID = id;
            MAA_Name = string.Empty; // Initialize
            Regiments = new List<Regiment>(); // Initialize
        }

        public void SetType(RegimentType type)
        {
            Type = type;
            if (type == RegimentType.Levy) MAA_Name = "Levy";
            if (type == RegimentType.Garrison) MAA_Name = "Garrison"; // Set MAA_Name for Garrison
        }
        public void SetType(RegimentType type, string maa_name)
        {
            MAA_Name = maa_name;
            Type = type;
        }

        public void SetRegiments(List<Regiment> regiments)
        {
            Regiments = regiments;

        }
        public void SetMax(string x)
        {
            Max = Int32.Parse(x);
        }
    }

    public class Regiment
    {
        public string ID { get; private set; }
        public string Index { get; private set; }
        public string Origin { get; private set; }
        public string OriginKey { get; private set; }
        public string OwningTitle { get; private set; }
        public string Owner { get; private set; }
        public string Max { get; private set; }
        public string CurrentNum { get; private set; }
        // CurrentNum changes from the men in the save to the men at the start of the battle, and then to the men left.
        // Multiplayer results need all three.
        public int SoldiersInSave { get; private set; }
        public int SoldiersAtStart { get; private set; }
        public Culture Culture { get; private set; }
        string county_key { get; set; }
        bool IsMercenary { get; set; }
        bool isGarrison { get; set; }

        public Regiment(string id, string index)
        {
            ID = id;
            Index = index;
            Origin = string.Empty; // Initialize
            OriginKey = string.Empty; // Initialize
            OwningTitle = string.Empty; // Initialize
            Owner = string.Empty; // Initialize
            Max = string.Empty; // Initialize
            CurrentNum = string.Empty; // Initialize
            Culture = new Culture(string.Empty); // Initialize with a default Culture
            county_key = string.Empty; // Initialize
        }

        //Getters
        public string GetCountyKey() { return county_key; }
        public bool isMercenary() { return IsMercenary; }
        public bool IsGarrison() { return isGarrison; }

        //Setters
        public void SetOwningTitle(string o) { this.OwningTitle = o; }
        public void SetOwner(string o) { this.Owner = o; }
        public void SetCulture(string id) { this.Culture = new Culture(id); }
        public void isMercenary(bool t) { this.IsMercenary = t; }
        public void IsGarrison(bool t) { this.isGarrison = t; }
        public void SetOrigin(string origin) { this.Origin = origin; }
        public void SetOriginKey(string key) { this.OriginKey = key; }
        public void SetMax(string max) { this.Max = max; }
        public void SetSoldiers(string soldiers) { this.CurrentNum = soldiers; }
        public void StoreSoldiersInSave() { SoldiersInSave = int.TryParse(CurrentNum, out int current) ? current : int.TryParse(Max, out int max) ? max : 0; }
        public void StoreSoldiersAtStart() { SoldiersAtStart = int.TryParse(CurrentNum, out int current) ? current : 0; }
        public void StoreCountyKey(string key) { this.county_key = key; }
        public void ChangeIndex(string index) { this.Index = index; }


    }

    public class Culture
    {
        public string ID { get; private set; }
        string CultureName { get; set; }
        string HeritageName { get; set; }

        public Culture(string id)
        {
            ID = id;
            CultureName = string.Empty; // Initialize
            HeritageName = string.Empty; // Initialize
        }
        public Culture(string id, string name, string heritage)
        {
            ID = id;
            CultureName = name;
            HeritageName = heritage;
        }

        public string GetCultureName()
        {
            if (CultureName is null)
                return "";
            else
                return CultureName;
        }
        public string GetHeritageName() { return HeritageName; }


        public void SetName(string t) { CultureName = t; }
        public void SetHeritage(string t) { HeritageName = t; }

    }

    public class Owner
    {
        string ID { get; set; }
        Culture Culture { get; set; }
        string PrimaryTitleKey { get; set; }
        string DynastyId { get; set; }
        public Owner(string iD)
        {
            ID = iD;
            Culture = new Culture(string.Empty); // Initialize with a default Culture
            PrimaryTitleKey = string.Empty; // Initialize
            DynastyId = string.Empty; // CC-325: no dynasty until parsed from the save file
        }

        public Owner(string iD, Culture culture)
        {
            ID = iD;
            Culture = culture;
            PrimaryTitleKey = string.Empty; // Initialize
            DynastyId = string.Empty; // CC-325: no dynasty until parsed from the save file
        }

        public void SetCulture(Culture culture) { Culture = culture; }
        public void SetPrimaryTitle(string t) { PrimaryTitleKey = t; }
        public void SetDynasty(string dynastyId) { DynastyId = dynastyId; }

        public string GetID() { return ID; }
        public Culture GetCulture() { return Culture; }
        public string GetPrimaryTitleKey() { return PrimaryTitleKey; }
        public string GetDynastyId() { return DynastyId; }
    }
}
