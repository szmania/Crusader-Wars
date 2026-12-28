using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Globalization; // Added for CultureInfo
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CrusaderWars.client;
using CrusaderWars.twbattle;
using CrusaderWars.unit_mapper;

namespace CrusaderWars.terrain
{
    public static class Deployments
    {
        private static readonly Random _random = new Random();

        //Radius
        static string ROTATION_0º = "0.00";
        static string ROTATION_180º = "3.14";
        static string ROTATION_360º = "6.28";

        // Siege center coordinates in meters
        private static string siege_center_x = "0.00";
        private static string siege_center_y = "0.00";

        public static string GetSiegeCenterX() { return siege_center_x; }
        public static string GetSiegeCenterY() { return siege_center_y; }


        struct Directions
        {
            static string SetSouth(DeploymentArea SOUTH_DEPLOYMENT_AREA)
            {
                string PR_Deployment = "<deployment_area>\n" +
                          $"<centre x =\"{SOUTH_DEPLOYMENT_AREA.X}\" y =\"{SOUTH_DEPLOYMENT_AREA.Y}\"/>\n" +
                          $"<width metres =\"{SOUTH_DEPLOYMENT_AREA.Width}\"/>\n" +
                          $"<height metres =\"{SOUTH_DEPLOYMENT_AREA.Height}\"/>\n" +
                          $"<orientation radians =\"{ROTATION_0º}\"/>\n" +
                          "</deployment_area>\n\n";
                return PR_Deployment;
            }
            static string SetWest(DeploymentArea WEST_DEPLOYMENT_AREA)
            {
                string PR_Deployment = "<deployment_area>\n" +
                          $"<centre x =\"{WEST_DEPLOYMENT_AREA.X}\" y =\"{WEST_DEPLOYMENT_AREA.Y}\"/>\n" +
                          $"<width metres =\"{WEST_DEPLOYMENT_AREA.Width}\"/>\n" +
                          $"<height metres =\"{WEST_DEPLOYMENT_AREA.Height}\"/>\n" +
                          $"<orientation radians =\"{ROTATION_180º}\"/>\n" +
                          "</deployment_area>\n\n";
                return PR_Deployment;
            }
            static string SetEast(DeploymentArea EAST_DEPLOYMENT_AREA)
            {
                string PR_Deployment = "<deployment_area>\n" +
                          $"<centre x =\"{EAST_DEPLOYMENT_AREA.X}\" y =\"{EAST_DEPLOYMENT_AREA.Y}\"/>\n" +
                          $"<width metres =\"{EAST_DEPLOYMENT_AREA.Width}\"/>\n" +
                          $"<height metres =\"{EAST_DEPLOYMENT_AREA.Height}\"/>\n" +
                          $"<orientation radians =\"{ROTATION_360º}\"/>\n" +
                          "</deployment_area>\n\n";
                return PR_Deployment;
            }
            static string SetNorth(DeploymentArea NORTH_DEPLOYMENT_AREA)
            {
                string PR_Deployment = "<deployment_area>\n" +
                          $"<centre x =\"{NORTH_DEPLOYMENT_AREA.X}\" y =\"{NORTH_DEPLOYMENT_AREA.Y}\"/>\n" +
                          $"<width metres =\"{NORTH_DEPLOYMENT_AREA.Width}\"/>\n" +
                          $"<height metres =\"{NORTH_DEPLOYMENT_AREA.Height}\"/>\n" +
                          $"<orientation radians =\"{ROTATION_180º}\"/>\n" +
                          "</deployment_area>\n\n";
                return PR_Deployment;
            }

            public static string? SetOppositeDirection(string direction, int total_soldiers, bool isGarrisonDeployment = false)
            {
                DeploymentArea DEPLOYMENT_AREA;
                switch (direction)
                {
                    case "N":
                        DEPLOYMENT_AREA = new DeploymentArea("S", ModOptions.DeploymentsZones(), total_soldiers, isGarrisonDeployment);
                        return Directions.SetSouth(DEPLOYMENT_AREA);
                    case "S":
                        DEPLOYMENT_AREA = new DeploymentArea("N", ModOptions.DeploymentsZones(), total_soldiers, isGarrisonDeployment);
                        return Directions.SetNorth(DEPLOYMENT_AREA);
                    case "E":
                        DEPLOYMENT_AREA = new DeploymentArea("W", ModOptions.DeploymentsZones(), total_soldiers, isGarrisonDeployment);
                        return Directions.SetWest(DEPLOYMENT_AREA);
                    case "W":
                        DEPLOYMENT_AREA = new DeploymentArea("E", ModOptions.DeploymentsZones(), total_soldiers, isGarrisonDeployment);
                        return Directions.SetEast(DEPLOYMENT_AREA);
                    default:
                        throw new ArgumentException($"Invalid direction provided: {direction}", nameof(direction));
                }
            }

            public static string? SetDirection(string direction, int total_soldiers, bool isGarrisonDeployment = false)
            {
                DeploymentArea DEPLOYMENT_AREA = new DeploymentArea(direction, ModOptions.DeploymentsZones(), total_soldiers, isGarrisonDeployment);
                switch (direction)
                {
                    case "N":
                        return Directions.SetNorth(DEPLOYMENT_AREA);
                    case "S":
                        return Directions.SetSouth(DEPLOYMENT_AREA);
                    case "E":
                        return Directions.SetEast(DEPLOYMENT_AREA);
                    case "W":
                        return Directions.SetWest(DEPLOYMENT_AREA);
                    default:
                        throw new ArgumentException($"Invalid direction provided: {direction}", nameof(direction));
                }
            }

            public static string GetOppositeDirection(string direction)
            {
                switch (direction)
                {
                    case "N":
                        return "S";
                    case "S":
                        return "N";
                    case "E":
                        return "W";
                    case "W":
                        return "E";
                    default:
                        throw new ArgumentException($"Invalid direction provided: {direction}", nameof(direction));
                }
            }
        }

        static string attacker_direction = "", defender_direction = "";

        // CC-171: ambush deployment zones registered by beta_SetAmbushDeployment, keyed by
        // deployment direction, so UnitsDeploymentsPosition can clamp units to the ambush
        // geometry instead of the standard direction-based zone. Cleared by the non-ambush
        // beta_Set* methods so the state never leaks into a following battle.
        static bool ambush_active = false;
        static readonly Dictionary<string, DeploymentArea> ambush_zones = new Dictionary<string, DeploymentArea>();

        /// <summary>True while the current battle uses ambush deployment geometry.</summary>
        public static bool IsAmbushDeploymentActive => ambush_active;

        /// <summary>CC-171: fetches the ambush zone registered for the given deployment direction.</summary>
        public static bool TryGetAmbushZone(string direction, out DeploymentArea? zone)
        {
            if (ambush_active && ambush_zones.TryGetValue(direction, out var found))
            {
                zone = found;
                return true;
            }
            zone = null;
            return false;
        }
        static string? attacker_deployment, defender_deployment = "";

        public static void beta_SetSidesDirections(int total_soldiers,
            (string x, string y, string[] attacker_dir, string[] defender_dir) battle_map, bool shouldRotateDeployment)
        {
            ambush_active = false; // CC-171: leave ambush geometry behind
            bool useRotatedDeployment = BattleState.AutofixDeploymentRotationOverride ?? shouldRotateDeployment;
            //All directions battle maps
            if (battle_map.attacker_dir[0] == "All")
            {
                string[] coords = { "N", "S", "E", "W" };
                int index = _random.Next(0, 4);
                attacker_direction = coords[index];
                defender_direction = Directions.GetOppositeDirection(attacker_direction);
                attacker_deployment = Directions.SetDirection(attacker_direction, total_soldiers);
                defender_deployment = Directions.SetOppositeDirection(attacker_direction, total_soldiers);
            }
            //Defined directions battle maps
            else
            {
                if (useRotatedDeployment)
                {
                    int defender_index = _random.Next(0, battle_map.attacker_dir.Length);
                    defender_direction = battle_map.attacker_dir[defender_index];
                    attacker_direction = Directions.GetOppositeDirection(defender_direction);
                    defender_deployment = Directions.SetDirection(defender_direction, total_soldiers);
                    attacker_deployment = Directions.SetOppositeDirection(defender_direction, total_soldiers);
                }
                else
                {
                    int defender_index = _random.Next(0, battle_map.defender_dir.Length);
                    defender_direction = battle_map.defender_dir[defender_index];
                    attacker_direction = Directions.GetOppositeDirection(defender_direction);
                    defender_deployment = Directions.SetDirection(defender_direction, total_soldiers);
                    attacker_deployment = Directions.SetOppositeDirection(defender_direction, total_soldiers);
                }
            }

        }

        public static void beta_SetSiegeDeployment((string x, string y, string[] attacker_dir, string[] defender_dir) battle_map, int total_soldiers, List<string>? besiegerOrientations)
        {
            ambush_active = false; // CC-171: sieges never use ambush geometry
            siege_center_x = "0.00";
            siege_center_y = "0.00";

            // 1. Determine Attacker Direction
            if (BattleState.AutofixAttackerDirectionOverride != null)
            {
                attacker_direction = BattleState.AutofixAttackerDirectionOverride;
                Program.Logger.Debug($"Autofix override: Attacker direction set to '{attacker_direction}'.");
            }
            else
            {
                string[] coords;
                if (besiegerOrientations != null && besiegerOrientations.Any())
                {
                    Program.Logger.Debug($"Using map-defined besieger orientations: [{string.Join(", ", besiegerOrientations)}]");
                    coords = besiegerOrientations.ToArray();
                }
                else
                {
                    Program.Logger.Debug("No map-defined besieger orientations. Using all directions.");
                    coords = new string[] { "N", "S", "E", "W" };
                }
                int index = _random.Next(0, coords.Length);
                attacker_direction = coords[index];
                BattleState.OriginalSiegeAttackerDirection = attacker_direction; // Store the initial direction
                Program.Logger.Debug($"Initial siege attacker direction set to '{attacker_direction}'.");
            }

            // 2. Determine Defender Direction
            defender_direction = "S"; // Default direction
            // Prevent attacker and defender directions from being the same, which confuses override logic.
            if (attacker_direction == defender_direction)
            {
                defender_direction = Directions.GetOppositeDirection(attacker_direction);
                Program.Logger.Debug($"Attacker and defender directions were the same. Changed defender direction to '{defender_direction}'.");
            }

            // 3. Create Deployments
            // Defender is at the center of the settlement.
            defender_deployment = Directions.SetDirection(defender_direction, total_soldiers, true);

            // Attacker is at the map edge.
            attacker_deployment = Directions.SetDirection(attacker_direction, total_soldiers);
        }

        /// <summary>
        /// CC-171 Phase 4/10: builds the ambush deployment geometry for a field battle.
        /// The ambusher side gets two flank zones (left/right of the map, keyed "W"/"E" so
        /// units face the map centre); the ambushee gets one narrow middle column
        /// (direction "N" so units stack vertically, facing top/bottom).
        /// Zone sizes are fractions of playable_boundary so Medium/Big/Huge, Dynamic and
        /// the autofix size override all scale for free.
        /// </summary>
        public static void SetAmbushDeployment(int total_soldiers, AmbushSide ambusherSide)
        {
            // Same playable_boundary source DeploymentArea uses; honour the autofix size
            // override for the category so the autofixer's map-size fix still applies.
            string map_size_source = BattleState.AutofixDeploymentSizeOverride ?? ModOptions.DeploymentsZones();
            // ModOptions.SetMapSize reads the raw option and ignores the autofix override,
            // so when the autofixer forces a size we map the category to its dimension directly.
            string map_dimension_str = map_size_source switch
            {
                "Medium" => "1000",
                "Big" => "1500",
                "Huge" => "2000",
                _ => ModOptions.SetMapSize(total_soldiers, false), // Dynamic (and unknown)
            };
            float map_dimension = float.Parse(map_dimension_str, CultureInfo.InvariantCulture);
            float playable_boundary = map_dimension / 2f;

            const float buffer = 100f;
            // CC-171 Phase 10c (single full-field ambusher zone): the ambusher gets ONE
            // <deployment_area> covering the whole battlefield minus the buffer on every
            // side, centred at (0,0) - a single block so the TW engine never has to
            // honour two areas per army.
            float zone_size = (playable_boundary - buffer) * 2f;
            // CC-171 Phase 10c: ambusher base direction is "W" (the full-field zone's
            // placement key); the ambushee uses "N" so its units stack in a central
            // vertical column facing top/bottom. Unit facing comes from the placement
            // keys via BattleFile's rotation table, not from the area orientation.

            // Ambusher XML: ONE <deployment_area> block covering the full field minus
            // the buffer, centred at (0,0). The area orientation is not a facing
            // encoding (Directions.SetNorth and SetWest both emit 3.14).
            DeploymentArea ambusher_zone = new DeploymentArea(0f, 0f, zone_size, zone_size);
            string ambusher_deployment_xml = EmitDeploymentArea(ambusher_zone, "3.14");

            // Ambushee XML: one narrow middle column running full map height.
            DeploymentArea column_zone = new DeploymentArea(0f, 0f, defender_column_width, defender_column_width * 2);
            string ambushee_deployment_xml = EmitDeploymentArea(column_zone, "3.14");

            // Register the zones so UnitsDeploymentsPosition clamps units to the ambush
            // geometry (ambusher full-field zone / ambushee central column).
            ambush_active = true;
            ambush_zones.Clear();
            ambush_zones["W"] = ambusher_zone;   // ambusher: full-field zone
            ambush_zones["N"] = column_zone;     // ambushee: anchors at bottom centre, rotation 3.14 = face SOUTH

            // Map AmbushSide (Player/Ai) onto the combat sides set by SetArmiesSides.
            // AmbushAmbusherCombatSide (set by BattleProcessor.ResolveAmbush) already records
            // the ambusher's combat side; fall back to the Player==attacker convention.
            string ambusher_combat_side = BattleState.AmbushAmbusherCombatSide
                ?? (ambusherSide == AmbushSide.Player ? "attacker" : "defender");
            string ambushee_combat_side = ambusher_combat_side == "attacker" ? "defender" : "attacker";

            if (ambusher_combat_side == "attacker")
            {
                attacker_direction = ambusher_direction;
                defender_direction = ambushee_direction;
                attacker_deployment = ambusher_deployment_xml;
                defender_deployment = ambushee_deployment_xml;
            }
            else
            {
                defender_direction = ambusher_direction;
                attacker_direction = ambushee_direction;
                defender_deployment = ambusher_deployment_xml;
                attacker_deployment = ambushee_deployment_xml;
            }

            BattleState.AmbushDeploymentApplied = true;
            Program.Logger.Debug($"Ambush deployment applied: ambusher side '{ambusherSide}' on combat side '{ambusher_combat_side}' " +
                $"(full-field zone {zone_size:F0}x{zone_size:F0} centred at (0,0), " +
                                $"ambushee central column {defender_column_width:F0}x{defender_column_width * 2:F0} (direction {ambushee_direction}). " +
                                $"Map size source '{map_size_source}', playable boundary {playable_boundary:F0}.");

            // Ambusher XML: ONE <deployment_area> block covering the full field minus
            // the buffer, centred at (0,0). The area orientation is not a facing
            // encoding (Directions.SetNorth and SetWest both emit 3.14).
            DeploymentArea ambusher_zone = new DeploymentArea(0f, 0f, zone_size, zone_size);
            string ambusher_deployment_xml = EmitDeploymentArea(ambusher_zone, "3.14");

            // Ambushee XML: one narrow middle column running full map height.
            DeploymentArea column_zone = new DeploymentArea(0f, 0f, defender_column_width, defender_column_width * 2);
            string ambushee_deployment_xml = EmitDeploymentArea(column_zone, "3.14");

            // Register the zones so UnitsDeploymentsPosition clamps units to the ambush
            // geometry (ambusher full-field zone / ambushee central column).
            ambush_active = true;
            ambush_zones.Clear();
            ambush_zones["W"] = ambusher_zone;   // ambusher: full-field zone
            ambush_zones["N"] = column_zone;     // ambushee: anchors at bottom centre, rotation 3.14 = face SOUTH

            // Map AmbushSide (Player/Ai) onto the combat sides set by SetArmiesSides.
            // AmbushAmbusherCombatSide (set by BattleProcessor.ResolveAmbush) already records
            // the ambusher's combat side; fall back to the Player==attacker convention.
            string ambusher_combat_side = BattleState.AmbushAmbusherCombatSide
                ?? (ambusherSide == AmbushSide.Player ? "attacker" : "defender");
            string ambushee_combat_side = ambusher_combat_side == "attacker" ? "defender" : "attacker";

            if (ambusher_combat_side == "attacker")
            {
                attacker_direction = ambusher_direction;
                defender_direction = ambushee_direction;
                attacker_deployment = ambusher_deployment_xml;
                defender_deployment = ambushee_deployment_xml;
            }
            else
            {
                defender_direction = ambusher_direction;
                attacker_direction = ambushee_direction;
                defender_deployment = ambusher_deployment_xml;
                attacker_deployment = ambushee_deployment_xml;
            }

            BattleState.AmbushDeploymentApplied = true;
            Program.Logger.Debug($"Ambush deployment applied: ambusher side '{ambusherSide}' on combat side '{ambusher_combat_side}' " +
                $"(full-field zone {zone_size:F0}x{zone_size:F0} centred at (0,0), " +
                                $"ambushee central column {defender_column_width:F0}x{defender_column_width * 2:F0} (direction {ambushee_direction}). " +
                                $"Map size source '{map_size_source}', playable boundary {playable_boundary:F0}.");
            string ambusher_direction = "W";
            string ambushee_direction = "N";
            // Ambushee column: 250 wide, 500 tall (2:1 ratio per req 3)
            const float defender_column_width = 250f;


            // Ambusher XML: ONE <deployment_area> block covering the full field minus
            // the buffer, centred at (0,0). The area orientation is not a facing
            // encoding (Directions.SetNorth and SetWest both emit 3.14).
            DeploymentArea ambusher_zone = new DeploymentArea(0f, 0f, zone_size, zone_size);
            string ambusher_deployment_xml = EmitDeploymentArea(ambusher_zone, "3.14");

            // Ambushee XML: one narrow middle column running full map height.
            DeploymentArea column_zone = new DeploymentArea(0f, 0f, defender_column_width, defender_column_width * 2);
            string ambushee_deployment_xml = EmitDeploymentArea(column_zone, "3.14");

            // Register the zones so UnitsDeploymentsPosition clamps units to the ambush
            // geometry (ambusher left/right flanks / ambushee central column).
            ambush_active = true;
            ambush_zones.Clear();
            ambush_zones["W"] = ambusher_zone;   // ambusher: full-field zone
            ambush_zones["N"] = column_zone;       // ambushee: anchors at bottom centre, rotation 3.14 = face SOUTH

            // Map AmbushSide (Player/Ai) onto the combat sides set by SetArmiesSides.
            // AmbushAmbusherCombatSide (set by BattleProcessor.ResolveAmbush) already records
            // the ambusher's combat side; fall back to the Player==attacker convention.
            string ambusher_combat_side = BattleState.AmbushAmbusherCombatSide
                ?? (ambusherSide == AmbushSide.Player ? "attacker" : "defender");
            string ambushee_combat_side = ambusher_combat_side == "attacker" ? "defender" : "attacker";

            if (ambusher_combat_side == "attacker")
            {
                attacker_direction = ambusher_direction;
                defender_direction = ambushee_direction;
                attacker_deployment = ambusher_deployment_xml;
                defender_deployment = ambushee_deployment_xml;
            }
            else
            {
                defender_direction = ambusher_direction;
                attacker_direction = ambushee_direction;
                defender_deployment = ambusher_deployment_xml;
                attacker_deployment = ambushee_deployment_xml;
            }

            BattleState.AmbushDeploymentApplied = true;
            Program.Logger.Debug($"Ambush deployment applied: ambusher side '{ambusherSide}' on combat side '{ambusher_combat_side}' " +
                                 $"(full-field zone {zone_size:F0}x{zone_size:F0} centred at (0,0), " +
                                 $"right flank {flank_width:F0}x{zone_height:F0} centred at ({playable_boundary * 0.5f:F0},0)); " +
                                 $"ambushee central column {defender_column_width:F0}x{defender_column_width * 2:F0} (direction {ambushee_direction}). " +
                                 $"Map size source '{map_size_source}', playable boundary {playable_boundary:F0}.");
        }
        private static string EmitDeploymentArea(DeploymentArea area, string orientation)
        {
            return "<deployment_area>\n" +
                      $"<centre x =\"{area.X}\" y =\"{area.Y}\"/>\n" +
                      $"<width metres =\"{area.Width}\"/>\n" +
                      $"<height metres =\"{area.Height}\"/>\n" +
                      $"<orientation radians =\"{orientation}\"/>\n" +
                      "</deployment_area>\n\n";
        }

        public static string? beta_GetDeployment(string combat_side)
        {

            switch (combat_side)
            {
                case "attacker":
                    return attacker_deployment;
                case "defender":
                    return defender_deployment;
            }

            return attacker_deployment;
        }
        public static string beta_GeDirection(string combat_side)
        {
            switch (combat_side)
            {
                case "attacker":
                    return attacker_direction;
                case "defender":
                    return defender_direction;
            }

            return attacker_direction;
        }

        public static string GetOppositeDirection(string direction)
        {
            return Directions.GetOppositeDirection(direction);
        }

        public static string? beta_GetReinforcementDeployment(string direction, int total_soldiers)
        {
            return Directions.SetDirection(direction, total_soldiers);
        }
    }

    public class DeploymentArea
    {
        //CENTER POSITIONS
        public string X { get; private set; }
        public string Y { get; private set; }

        //AREA DIAMETER
        public string Width { get; private set; }
        public string Height { get; private set; }

        //MAP SIZE OPTION
        string MapSize { get; set; } = string.Empty;

        public float MinX { get; private set; }
        public float MaxX { get; private set; }
        public float MinY { get; private set; }
        public float MaxY { get; private set; }

        public DeploymentArea(string direction, string option_map_size, int total_soldiers, bool isGarrisonDeployment = false)
        {
            float centerX, centerY, width, height;

            // Check for manual overrides from the Deployment Zone Tool
            var attackerOverride = BattleState.DeploymentZoneOverrideAttacker;
            var defenderOverride = BattleState.DeploymentZoneOverrideDefender;
            string globalAttackerDir = Deployments.beta_GeDirection("attacker");
            bool isAttacker = (direction == globalAttackerDir);

            Program.Logger.Debug($"--- DeploymentArea ---");
            Program.Logger.Debug($"Direction: '{direction}', Global Attacker Direction: '{globalAttackerDir}', Is Attacker: {isAttacker}");
            Program.Logger.Debug($"Attacker Override is {(attackerOverride == null ? "NULL" : "PRESENT")}");
            Program.Logger.Debug($"Defender Override is {(defenderOverride == null ? "NULL" : "PRESENT")}");


            if (isAttacker && attackerOverride != null)
            {
                centerX = attackerOverride.X;
                centerY = attackerOverride.Y;
                width = attackerOverride.Width;
                height = attackerOverride.Height;
                Program.Logger.Debug($"Applying manual override for Attacker zone: X={centerX}, Y={centerY}, W={width}, H={height}");
            }
            else if (!isAttacker && defenderOverride != null)
            {
                centerX = defenderOverride.X;
                centerY = defenderOverride.Y;
                width = defenderOverride.Width;
                height = defenderOverride.Height;
                Program.Logger.Debug($"Applying manual override for Defender zone: X={centerX}, Y={centerY}, W={width}, H={height}");
            }
            else
            {
                // Original logic if no override is present
                if (BattleState.IsSiegeBattle && isGarrisonDeployment)
                {
                    // Special case for the central garrison deployment area
                    centerX = 0f;
                    centerY = 0f;
                    string width_str = BattleStateBridge.BesiegedDeploymentWidth ?? "1500";
                    string height_str = BattleStateBridge.BesiegedDeploymentHeight ?? "1500";
                    float.TryParse(width_str, NumberStyles.Any, CultureInfo.InvariantCulture, out width);
                    float.TryParse(height_str, NumberStyles.Any, CultureInfo.InvariantCulture, out height);
                }
                else
                {
                    // Determine MapSize category ("Medium", "Big", "Huge")
                    string map_size_source = BattleState.AutofixDeploymentSizeOverride ?? option_map_size;
                    if (map_size_source == "Dynamic")
                    {
                        if (BattleState.IsSiegeBattle)
                        {
                            int holdingLevel = Sieges.GetHoldingLevel();
                            if (holdingLevel <= 2) { MapSize = "Medium"; }
                            else if (holdingLevel <= 4) { MapSize = "Big"; }
                            else { MapSize = "Huge"; }
                        }
                        else // Field battle
                        {
                            if (total_soldiers <= 5000) { MapSize = "Medium"; }
                            else if (total_soldiers > 5000 && total_soldiers < 20000) { MapSize = "Big"; }
                            else if (total_soldiers >= 20000) { MapSize = "Huge"; }
                            else { MapSize = "Medium"; }
                        }
                    }
                    else
                    {
                        MapSize = map_size_source;
                    }

                    // Determine playable area boundary
                    string map_dimension_str = ModOptions.SetMapSize(total_soldiers, BattleState.IsSiegeBattle);
                    float map_dimension = float.Parse(map_dimension_str, CultureInfo.InvariantCulture);
                    float playable_boundary = map_dimension / 2f;

                    // Determine deployment zone dimensions and position
                    if (BattleState.IsSiegeBattle) // Besieger (Attacker) Deployment
                    {
                        float inter_zone_buffer = 125f; // Space between defender and attacker zones
                        float map_edge_buffer = 50f;   // Space between attacker zone and map edge

                        string defender_width_str = BattleStateBridge.BesiegedDeploymentWidth ?? "1500";
                        float.TryParse(defender_width_str, NumberStyles.Any, CultureInfo.InvariantCulture, out float defender_width_val);
                        float defender_radius = defender_width_val / 2f;

                        float attacker_depth = playable_boundary - defender_radius - inter_zone_buffer - map_edge_buffer;
                        if (attacker_depth < 50f) attacker_depth = 50f;

                        if (direction == "N" || direction == "S")
                        {
                            width = (playable_boundary - map_edge_buffer) * 2f;
                            height = attacker_depth;
                            centerX = 0f;
                            centerY = defender_radius + inter_zone_buffer + (attacker_depth / 2f);
                            if (direction == "S")
                            {
                                centerY = -centerY;
                            }
                        }
                        else // "E" or "W"
                        {
                            height = (playable_boundary - map_edge_buffer) * 2f;
                            width = attacker_depth;
                            centerY = 0f;
                            centerX = defender_radius + inter_zone_buffer + (attacker_depth / 2f);
                            if (direction == "W")
                            {
                                centerX = -centerX;
                            }
                        }
                    }
                    else // Field Battle
                    {
                        float buffer = 100f;
                        if (direction == "N" || direction == "S")
                        {
                            // Horizontal deployment (along top or bottom edge)
                            width = (playable_boundary - buffer) * 2f;
                            height = GetDeploymentDepth(playable_boundary, buffer);
                            centerX = 0f;
                            centerY = playable_boundary - buffer - (height / 2f);
                            if (direction == "S")
                            {
                                centerY = -centerY;
                            }
                        }
                        else // "E" or "W"
                        {
                            // Vertical deployment (along left or right edge)
                            height = (playable_boundary - buffer) * 2f;
                            width = GetDeploymentDepth(playable_boundary, buffer);
                            centerY = 0f;
                            centerX = playable_boundary - buffer - (width / 2f);
                            if (direction == "W")
                            {
                                centerX = -centerX;
                            }
                        }
                    }
                }
            }

            // Assign final string values
            this.X = centerX.ToString("F2", CultureInfo.InvariantCulture);
            this.Y = centerY.ToString("F2", CultureInfo.InvariantCulture);
            this.Width = width.ToString("F2", CultureInfo.InvariantCulture);
            this.Height = height.ToString("F2", CultureInfo.InvariantCulture);

            // Set Min/Max for unit placement clamping
            this.MinX = centerX - (width / 2f);
            this.MaxX = centerX + (width / 2f);
            this.MinY = centerY - (height / 2f);
            this.MaxY = centerY + (height / 2f);
        }

        /// <summary>
        /// CC-171 Phase 4: explicit-geometry constructor for ambush deployment zones.
        /// Centre/width/height are supplied directly; Min/Max are computed exactly as the
        /// direction-based constructor does at the end of its body. The existing
        /// direction-based path is untouched so field/siege geometry stays byte-identical.
        /// </summary>
        public DeploymentArea(float centerX, float centerY, float width, float height)
        {
            this.X = centerX.ToString("F2", CultureInfo.InvariantCulture);
            this.Y = centerY.ToString("F2", CultureInfo.InvariantCulture);
            this.Width = width.ToString("F2", CultureInfo.InvariantCulture);
            this.Height = height.ToString("F2", CultureInfo.InvariantCulture);

            // Set Min/Max for unit placement clamping (same maths as the direction ctor)
            this.MinX = centerX - (width / 2f);
            this.MaxX = centerX + (width / 2f);
            this.MinY = centerY - (height / 2f);
            this.MaxY = centerY + (height / 2f);
        }
        private float GetDeploymentDepth(float playable_boundary, float buffer)
        {
            if (BattleState.IsSiegeBattle)
            {
                // For siege attacker, depth is the space between defender zone and map edge.
                string width_str = BattleStateBridge.BesiegedDeploymentWidth ?? "1500";
                float.TryParse(width_str, NumberStyles.Any, CultureInfo.InvariantCulture, out float width);
                float defender_radius = width / 2f;

                float depth = playable_boundary - defender_radius - buffer;
                return depth < 50f ? 50f : depth; // ensure minimum depth
            }
            else // Field battle
            {
                switch (MapSize)
                {
                    case "Medium": return 200f;
                    case "Big": return 300f;
                    case "Huge": return 400f;
                    default: return 250f;
                }
            }
        }
    }

    class UnitsDeploymentsPosition
    {
        //UNITS DEPLOYMENT AREA DEFAULT POSITION
        public int X { get; private set; }
        public int Y { get; private set; }

        //DEPLOYMENT AREA DIRECTION
        public string Direction { get; private set; }

        //MAP SIZE USER OPTION
        private string MapSize { get; set; }

        private DeploymentArea _deploymentArea = new DeploymentArea("N", "Medium", 0);

        /// <summary>
        /// Dynamic constructor for units positioning
        /// </summary>
        /// <param name="direction"></param>
        /// <param name="option_map_size"></param>
        /// <param name="total_soldiers"></param>
        public UnitsDeploymentsPosition(string direction, string option_map_size, int total_soldiers, bool isReinforcement = false)
        {
            Direction = direction;
            MapSize = option_map_size;

            bool isGarrisonDeployment = false;
            if (BattleState.IsSiegeBattle)
            {
                // A garrison is a defender that is NOT a reinforcement.
                bool isDefenderSide = (direction == Deployments.beta_GeDirection("defender"));
                if (isDefenderSide && !isReinforcement)
                {
                    isGarrisonDeployment = true;
                }
            }

            // CC-171: in ambush battles, clamp units to the registered ambush zone for this
            // direction (ambusher flank zone / ambushee middle column) instead of the
            // standard direction-based zone.
            if (Deployments.TryGetAmbushZone(direction, out DeploymentArea? ambushZone) && ambushZone != null)
            {
                _deploymentArea = ambushZone;
            }
            else
            {
                _deploymentArea = new DeploymentArea(direction, option_map_size, total_soldiers, isGarrisonDeployment);
            }

            if (BattleState.IsSiegeBattle)
            {
                if (isGarrisonDeployment)
                {
                    // Garrison (Defender, not reinforcement) - Starts at the center.
                    // Use the pre-calculated meter coordinates for the siege center.
                    float.TryParse(Deployments.GetSiegeCenterX(), NumberStyles.Any, CultureInfo.InvariantCulture, out float x_float);
                    float.TryParse(Deployments.GetSiegeCenterY(), NumberStyles.Any, CultureInfo.InvariantCulture, out float y_float);
                    X = (int)x_float;
                    Y = (int)y_float;
                }
                else // Besieger or Relief Army - Starts at the edge.
                {
                    BattleMap(option_map_size, total_soldiers);
                    UnitsPositionament();
                }
            }
            else // Field battle
            {
                BattleMap(option_map_size, total_soldiers);
                UnitsPositionament();
            }
        }

        /// <summary>
        /// Default values for unit positioning
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>

        public UnitsDeploymentsPosition(int x, int y)
        {
            X = x;
            Y = y;
            Direction = string.Empty; // Initialize Direction
            MapSize = string.Empty;   // Initialize MapSize
            _deploymentArea = new DeploymentArea("N", "Medium", 0); // Initialize to default
            // _deploymentArea is not initialized here, as this constructor is for default values, not dynamic deployment.
            // If this constructor is used for units that need boundary checks, _deploymentArea would need to be passed or initialized differently.
            // For now, assuming this constructor is for fixed positions not requiring dynamic boundary checks.
        }

        public void AddUnitXSpacing(string direction)
        {
            int xSpacing = 15; //old 30
            float newX = this.X; // Use float for calculation

            if (direction is "N" || direction is "S")
            {
                newX -= xSpacing;
            }
            else if (direction is "E")
            {
                xSpacing = 10; //old 15
                newX += xSpacing;
            }
            else if (direction is "W")
            {
                xSpacing = 10; //old 15
                newX -= xSpacing;
            }

            float clampedX = Math.Clamp(newX, _deploymentArea.MinX, _deploymentArea.MaxX);
            if (clampedX != newX)
            {
                Program.Logger.Debug($"WARNING: Unit X coordinate ({newX}) exceeded deployment boundary. Clamped to {clampedX}. Army may be too large for the deployment zone.");
            }
            this.X = (int)clampedX;
        }
        public void AddUnitYSpacing(string direction)
        {
            int ySpacing = 10; //old 15
            float newY = this.Y; // Use float for calculation

            if (direction is "N")
            {
                newY += ySpacing;
            }
            else if (direction is "S")
            {
                newY -= ySpacing;
            }
            else if (direction is "E" || direction is "W")
            {
                ySpacing = 15; //old 30
                newY += ySpacing;
            }

            float clampedY = Math.Clamp(newY, _deploymentArea.MinY, _deploymentArea.MaxY);
            if (clampedY != newY)
            {
                Program.Logger.Debug($"WARNING: Unit Y coordinate ({newY}) exceeded deployment boundary. Clamped to {clampedY}. Army may be too large for the deployment zone.");
            }
            this.Y = (int)clampedY;
        }


        private void BattleMap(string option_map_size, int total_soldiers)
        {
            string map_size_source = BattleState.AutofixDeploymentSizeOverride ?? option_map_size;
            if (map_size_source == "Dynamic")
            {
                if (BattleState.IsSiegeBattle)
                {
                    int holdingLevel = Sieges.GetHoldingLevel();
                    if (holdingLevel <= 2) { MapSize = "Medium"; }
                    else if (holdingLevel <= 4) { MapSize = "Big"; }
                    else { MapSize = "Huge"; }
                }
                else // Field battle
                {
                    if (total_soldiers <= 5000)
                    {
                        MapSize = "Medium";
                    }
                    else if (total_soldiers > 5000 && total_soldiers < 20000)
                    {
                        MapSize = "Big";
                    }
                    else if (total_soldiers >= 20000)
                    {
                        MapSize = "Huge";
                    }
                    else
                    {
                        MapSize = "Medium"; // Default to medium if total_soldiers is outside expected range
                    }
                }
            }
            else
            {
                MapSize = map_size_source;
            }
        }

        public void InverseDirection()
        {
            if (Direction == "N")
            {
                Direction = "S";
            }
            else if (Direction == "S")
            {
                Direction = "N";
            }
            else if (Direction == "E")
            {
                Direction = "W";
            }
            else if (Direction == "W")
            {
                Direction = "E";
            }
        }

        private void UnitsPositionament()
        {
            float centerX = float.Parse(_deploymentArea.X, CultureInfo.InvariantCulture);
            float centerY = float.Parse(_deploymentArea.Y, CultureInfo.InvariantCulture);

            switch (Direction)
            {
                case "N":
                    X = (int)centerX;
                    Y = (int)_deploymentArea.MinY;
                    break;
                case "S":
                    X = (int)centerX;
                    Y = (int)_deploymentArea.MaxY;
                    break;
                case "E":
                    X = (int)_deploymentArea.MinX;
                    Y = (int)centerY;
                    break;
                case "W":
                    X = (int)_deploymentArea.MaxX;
                    Y = (int)centerY;
                    break;
                default:
                    throw new InvalidOperationException($"Invalid direction '{Direction}' encountered during unit positioning.");
            }
        }
    }


}
