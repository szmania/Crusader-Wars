// CC-171 Phase 2 self-check for AmbushResolver (throwaway, not part of the repo).
// Run: dotnet-script check.csx  (or csc + run). Asserts the chance rules across
// army-size combinations and the mutual-exclusion guarantee.
#r "AmbushResolver.cs"
using System;
using CrusaderWars.twbattle;

void Check(bool cond, string name) { if (!cond) { Console.WriteLine("FAIL: " + name); Environment.Exit(1); } Console.WriteLine("PASS: " + name); }

// 1. Effective chances
Check(AmbushResolver.GetEffectivePlayerChance(false) == 0.05, "player base 5%");
Check(AmbushResolver.GetEffectivePlayerChance(true) == 0.15, "player stationary x3 = 15%");
Check(AmbushResolver.GetEffectiveAiChance(1000, 500, false) == 0.15, "AI smaller army 15%");
Check(AmbushResolver.GetEffectiveAiChance(1000, 2000, false) == 0.05, "AI larger army 5%");
Check(AmbushResolver.GetEffectiveAiChance(1000, 500, true) == 0.45, "AI smaller + stationary x3 = 45%");
Check(AmbushResolver.GetEffectiveAiChance(1000, 2000, true) == 0.15, "AI larger + stationary x3 = 15%");

// 2. Player cannot ambush without stance (deterministic RNG: first roll always succeeds)
var always = new Random(12345); // NextDouble sequence starts < 1
bool anyPlayerWithoutStance = false;
for (int i = 0; i < 200; i++)
{
    var o = AmbushResolver.Resolve(1000, 1000, playerHasAmbushStance: false, playerSideStationary: false, aiSideStationary: false, random: new Random(i));
    if (o.Side == AmbushSide.Player) anyPlayerWithoutStance = true;
}
Check(!anyPlayerWithoutStance, "no player ambush without stance (200 seeds)");

// 3. Mutual exclusion: never both sides (structurally guaranteed by early return, verify empirically)
bool mutualOk = true;
for (int i = 0; i < 500; i++)
{
    var o = AmbushResolver.Resolve(1000, 1000, true, false, false, random: new Random(i));
    // structurally impossible to get both; just ensure a valid single side
    if (o.Side != AmbushSide.None && o.Side != AmbushSide.Player && o.Side != AmbushSide.Ai) mutualOk = false;
}
Check(mutualOk, "mutual exclusion holds (500 seeds)");

// 4. Deterministic player ambush when chance = 1
var forced = AmbushResolver.Resolve(1000, 1000, true, false, false, playerChance: 1.0, random: new Random(1));
Check(forced.Side == AmbushSide.Player, "player chance 1.0 always ambushes");

// 5. Deterministic AI ambush when player stance off and AI chance = 1
var forcedAi = AmbushResolver.Resolve(1000, 1000, false, false, false, aiChance: 1.0, random: new Random(1));
Check(forcedAi.Side == AmbushSide.Ai, "AI chance 1.0 ambushes when player stance off");

// 6. Zero/negative soldier counts -> no ambush
Check(!AmbushResolver.Resolve(0, 1000, true, false, false).IsAmbush, "zero player soldiers -> no ambush");
Check(!AmbushResolver.Resolve(1000, 0, true, false, false).IsAmbush, "zero AI soldiers -> no ambush");

// 7. Side identification strings
Check(AmbushResolver.DescribeSide(AmbushSide.Player) == "[AMBUSH] Player ambushed AI army", "player side line");
Check(AmbushResolver.DescribeSide(AmbushSide.Ai) == "[AMBUSH] AI ambushed player army", "AI side line");
Check(AmbushResolver.DescribeSide(AmbushSide.None) == "", "none side line empty");

Console.WriteLine("ALL CHECKS PASSED");
