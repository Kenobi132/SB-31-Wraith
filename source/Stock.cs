// Gets the Wraith into normal missions: factories turn it out and each side starts with some, without a mission made for it.
// Each time a factory finishes an Alkyon, its side also gets a Wraith. A side with no Alkyon factory (BDF in Cold Front) gets one with each Darkreach instead.
// A side whose mission gives it three or more of those factories (both sides in Cold Front) gets one with every second bomber, or there would be too many.
// The bomber itself is still built, and the game's mission files are not touched. Only the host counts. A mission that already has Wraiths in it is left exactly as it was made.
// The idea of counting along with a bomber's factory comes from MangoHabanero99's A-55B Evictor.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace WraithHelper
{
    static class Stock
    {
        public enum Sides { Both, PALA, BDF, Neither }
        const string First = "FastBomber1", Second = "Darkreach";      // Alkyon, Darkreach
        static ConfigEntry<Sides> Who; static ConfigEntry<bool> Start;
        static readonly System.Reflection.FieldInfo Done = AccessTools.Field(typeof(Factory), "lastProductionTime"), Makes = AccessTools.Field(typeof(Factory), "productionUnit"), At = AccessTools.Field(typeof(Factory), "attachedUnit");

        internal static void Settings(ConfigFile c)
        {
            Who = c.Bind("Normal missions", "Who gets Wraiths", Sides.Both, "Which side's factories supply Wraiths in missions that were not made for it: one with every Alkyon, or with every Darkreach where the side builds no Alkyons. A side with three or more such factories gets one for every two bombers. AI pilots can fly them too. The host's setting counts.");
            Start = c.Bind("Normal missions", "Wraiths at the start", true, "A side that starts a mission with Alkyons or Darkreaches also starts with as many Wraiths. Takes effect from the next mission.");
        }

        static bool Gets(FactionHQ hq)
        {
            var name = hq != null && hq.faction != null ? hq.faction.factionName : null;
            return Who.Value == Sides.Both || Who.Value == Sides.PALA && name == "Primeva" || Who.Value == Sides.BDF && name == "Boscali";
        }

        static Mission seen; static bool own;
        static bool MadeForIt(Mission m)
        {
            if (m == null) return true; if (ReferenceEquals(m, seen)) return own; seen = m;
            own = m.factions.Any(f => f.supplies != null && f.supplies.Any(s => s.UnitType == Helper.Key)) || m.buildings.Any(b => b.factoryOptions != null && b.factoryOptions.productionType == Helper.Key);
            return own;
        }

        static readonly Dictionary<FactionHQ, int> skipped = new Dictionary<FactionHQ, int>();      // each side has a new FactionHQ in every mission, so this starts afresh by itself
        // true for every second bomber of a side with many bomber factories. Goes by the mission as it was made, so losing or capturing one doesn't change the pace
        static bool Skip(FactionHQ hq, string key)
        {
            var m = MissionManager.CurrentMission; if (m == null || m.buildings.Count(b => b.faction == hq.faction.factionName && b.factoryOptions != null && b.factoryOptions.productionType == key) < 3) return false;
            skipped.TryGetValue(hq, out int n); skipped[hq] = ++n; return n % 2 == 1;
        }

        static AircraftDefinition Wraith() => Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(Helper.Key, out var d) ? d as AircraftDefinition : null;

        // ---------------------------------------------------------------- a factory finishes a plane
        public static void BeforeProduce(Factory __instance, out float __state) => __state = (float)Done.GetValue(__instance);
        public static void AfterProduce(Factory __instance, float __state)
        {
            try
            {
                if ((float)Done.GetValue(__instance) == __state || !__instance.IsServer || !(Makes.GetValue(__instance) is AircraftDefinition made)) return; bool second = made.jsonKey == Second; if (!second && made.jsonKey != First) return;
                var unit = At.GetValue(__instance) as Unit; var hq = unit != null ? unit.NetworkHQ : null; if (hq == null || !Gets(hq) || MadeForIt(MissionManager.CurrentMission)) return;
                // looked up each time: factories are captured and destroyed
                if (second && UnityEngine.Object.FindObjectsByType<Factory>(FindObjectsSortMode.None).Any(f => Makes.GetValue(f) is AircraftDefinition d && d.jsonKey == First && At.GetValue(f) is Unit u && u != null && !u.disabled && u.NetworkHQ == hq)) return;
                var ours = Wraith(); if (ours == null || Skip(hq, made.jsonKey)) return; hq.AddSupplyUnit(ours, 1); Helper.Say.LogInfo("a Wraith for " + hq.faction.factionName + ", along with " + made.unitName + "; in stock now: " + hq.GetUnitSupply(ours));
            }
            catch (Exception e) { Once("factories", e); }
        }

        // ---------------------------------------------------------------- the start of a mission
        public static void AfterLoad(FactionHQ __instance, Mission mission)
        {
            try
            {
                if (!Start.Value || !__instance.IsServer || !Gets(__instance) || MadeForIt(mission)) return; var ours = Wraith(); if (ours == null || __instance.GetUnitSupply(ours) > 0) return;
                int n = Count(__instance, First); if (n == 0) n = Count(__instance, Second); if (n == 0) return;
                __instance.ModifyUnitSupply(ours, n); Helper.Say.LogInfo(__instance.faction.factionName + " starts with " + n + " Wraith" + (n > 1 ? "s" : ""));
            }
            catch (Exception e) { Once("starting stock", e); }
        }
        static int Count(FactionHQ hq, string key) => Encyclopedia.Lookup.TryGetValue(key, out var d) && d is AircraftDefinition a ? hq.GetUnitSupply(a) : 0;

        static readonly HashSet<string> told = new HashSet<string>();
        static void Once(string what, Exception e) { if (told.Add(what)) Helper.Say.LogWarning(what + ": no Wraiths from here, " + e); }
    }
}
