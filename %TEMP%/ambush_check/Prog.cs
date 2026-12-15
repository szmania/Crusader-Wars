// CC-171 ambush resolver self-check (throwaway harness, outside the repo)
using System;
using CrusaderWars.twbattle;

static class Prog
{
    static int failures = 0;

    static void Check(bool cond, string name)
    {
        if (!cond) { Console.WriteLine("FAIL: " + name); failures++; }
        else Console.WriteLine("PASS: " + name);
    }

    static int Main()
    {
        // 1. Base chances
        Check(Math.Abs(AmbushResolver.GetEffectivePlayerChance(false) - 0.05) < 1e-9, "player base 5%");
        Check(Math.Abs(AmbushResolver.GetEffectiveAiChance(1000, 2000, false) - 0.05) < 1e-9, "AI larger 5%");

        // 2. AI smaller army -> 15%
        Check(Math.Abs(AmbushResolver.GetEffectiveAiChance(1000, 500, false) - 0.15) < 1e-9, "AI smaller army 15%");
        Check(Math.Abs(AmbushResolver.GetEffectiveAiChance(1000, 1000, false) - 0.05) < 1e-9, "equal armies 5%");

        // 3. Stationary x3
        Check(Math.Abs(AmbushResolver.GetEffectivePlayerChance(true) - 0.15) < 1e-9, "player stationary x3 = 15%");
        Check(Math.Abs(AmbushResolver.GetEffectiveAiChance(1000, 2000, true) - 0.15) < 1e-9, "AI stationary x3 = 15%");
        Check(Math.Abs(AmbushResolver.GetEffectiveAiChance(1000, 500, true) - 0.45) < 1e-9, "AI smaller + stationary = 45%");

        // 4. Player cannot ambush without stance (100 seeds, chance 1.0 to remove randomness)
        bool anyPlayerWithoutStance = false;
        for (int i = 0; i < 100; i++)
        {
            var o = AmbushResolver.Resolve(1000, 1000, false, false, true, playerChance: 1.0, random: new Random(i));
            if (o.Side == AmbushSide.Player) anyPlayerWithoutStance = true;
        }
        Check(!anyPlayerWithoutStance, "no player ambush without stance (100 seeds, chance 1.0)");

        // 5. Mutual exclusion: with both sides eligible at chance 1.0, player always wins
        bool mutualOk = true;
        for (int i = 0; i < 100; i++)
        {
            var o = AmbushResolver.Resolve(1000, 1000, true, false, false, playerChance: 1.0, aiChance: 1.0, random: new Random(i));
            if (o.Side != AmbushSide.Player) mutualOk = false;
        }
        Check(mutualOk, "mutual exclusion - player wins ties (100 seeds)");

        // 6. Deterministic outcomes
        Check(AmbushResolver.Resolve(1000, 1000, true, false, false, playerChance: 1.0, random: new Random(1)).Side == AmbushSide.Player, "player chance 1.0 ambushes");
        Check(AmbushResolver.Resolve(1000, 1000, false, false, false, aiChance: 1.0, random: new Random(1)).Side == AmbushSide.Ai, "AI chance 1.0 ambushes (stance off)");
        Check(AmbushResolver.Resolve(1000, 1000, true, false, false, playerChance: 0.0, aiChance: 0.0, random: new Random(1)).Side == AmbushSide.None, "zero chances -> no ambush");

        // 7. Invalid army sizes -> no ambush
        Check(!AmbushResolver.Resolve(0, 1000, true, false, false, playerChance: 1.0, aiChance: 1.0).IsAmbush, "zero player soldiers -> none");
        Check(!AmbushResolver.Resolve(1000, -5, true, false, false, playerChance: 1.0, aiChance: 1.0).IsAmbush, "negative AI soldiers -> none");

        // 8. Side identification lines (exact plan format)
        Check(AmbushResolver.DescribeSide(AmbushSide.Player) == "[AMBUSH] Player ambushed AI army", "player side line");
        Check(AmbushResolver.DescribeSide(AmbushSide.Ai) == "[AMBUSH] AI ambushed player army", "AI side line");
        Check(AmbushResolver.DescribeSide(AmbushSide.None) == string.Empty, "none side line empty");

        // 9. Randomness sanity: at 5% over 20000 trials the ambush rate should land near 0.05
        int ambushes = 0;
        var rng = new Random(7);
        for (int i = 0; i < 20000; i++)
        {
            if (AmbushResolver.Resolve(1000, 1000, false, false, false, random: rng).Side == AmbushSide.Ai) ambushes++;
        }
        double rate = (double)ambushes / 20000.0;
        Check(rate > 0.03 && rate < 0.07, $"5% rate sanity check (observed {rate:P2})");

        Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
        return failures == 0 ? 0 : 1;
    }
}
