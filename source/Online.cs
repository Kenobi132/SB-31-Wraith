// Two things on the host's side of a multiplayer game.
// 1. The game kicks a guest whose plane averages more than 900 m/s over 20 positions, taking it for a cheat. No stock plane gets there; the Wraith cruises above it, so its guests were thrown out within seconds.
//    The Wraith gets a limit of its own, a little above what it can really do. Every other plane keeps the game's, and the check itself stays on.
// 2. An AI pilot that finds no runway to take off from makes the game report an error 50 times a second, whatever it flies. The game handles having no runway everywhere but in one line, so that line is skipped.
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.NetworkTransforms;

namespace WraithHelper
{
    static class Online
    {
        const float Stock = 900f, Ours = 1700f;      // m/s. Top speed is about 1,400
        static readonly System.Reflection.FieldInfo Owner = AccessTools.Field(typeof(ClientAuthChecks_Simple), "owner");
        static readonly System.Reflection.FieldInfo Runway = AccessTools.Field(typeof(AIPilotTakeoffState), "runwayUsage"), Cleared = AccessTools.Field(typeof(AIPilotTakeoffState), "takeoffQueueCleared");

        public static float Limit(ClientAuthChecks_Simple check)
        {
            try { var a = (Owner.GetValue(check) as AircraftNetworkTransform)?.Aircraft; return a != null && a.definition != null && a.definition.jsonKey == Helper.Key ? Ours : Stock; }
            catch { return Stock; }
        }

        public static IEnumerable<CodeInstruction> Raise(IEnumerable<CodeInstruction> code)
        {
            int n = 0;
            foreach (var c in code)
            {
                if (c.opcode == OpCodes.Ldc_R4 && c.operand is float f && f == Stock)
                {
                    n++; yield return new CodeInstruction(OpCodes.Ldarg_0) { labels = c.labels, blocks = c.blocks }; yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Online), nameof(Limit)));
                }
                else yield return c;
            }
            if (n != 1) throw new Exception("the speed limit was found " + n + " times");
        }

        public static void NoRunway(AIPilotTakeoffState __instance, out bool __state) { __state = !(bool)Cleared.GetValue(__instance) && Runway.GetValue(__instance) == null; if (__state) Cleared.SetValue(__instance, true); }
        public static void PutBack(AIPilotTakeoffState __instance, bool __state) { if (__state) Cleared.SetValue(__instance, false); }     // in case it does get a runway later
    }
}
