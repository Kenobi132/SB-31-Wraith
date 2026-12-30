// SB-31 Wraith helper: the few things a stock aircraft has no setting for.
//  - ramjets: extra fuel use, flame turning from orange to blue, longer flame, a short message when they light
//  - intake ramps, side vents, engine fans, canopy rams, rudder pedals and gear lever move
//  - belly camera: longer sight range while the camera sits in the belly slot
//  - overspeed warning moved to the Wraith's own limit
//  - place in the hangar list: straight after the C-75 Mercator
// It only ever touches the SB-31.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyTitle("SB-31 Wraith")] [assembly: AssemblyProduct("SB-31 Wraith")] [assembly: AssemblyVersion("1.0.0")] [assembly: AssemblyFileVersion("1.0.0")]

namespace WraithHelper
{
    [BepInPlugin("sb31.wraith.helper", "SB-31 Wraith", "1.0.0")]
    public class Helper : BaseUnityPlugin
    {
        public const string Key = "SB31_Wraith", After = "CargoJet1";
        internal static ConfigEntry<float> BlueGlow, OrangeHeat, OrangeGlow, RamStart, RamFull, RamLength, RamFuel, DryFuel, TipLift, TipSave, TipDrag, FastDrag, TurnDrag, SkinHeat, HeatSense, HeatSeen, Soft;
        internal static ConfigEntry<bool> Message, Test, Solid, Log_;
        internal static BepInEx.Logging.ManualLogSource Say;

        // Settings that change how the aircraft flies, senses or burns fuel only count in single player and for whoever hosts. A guest in someone else's game always gets the standard values, so nobody can give themselves an edge
        internal static float Fair(Aircraft a, ConfigEntry<float> e) => a != null && a.IsServer ? e.Value : (float)e.DefaultValue;

        void Awake()
        {
            Say = Logger;
            OrangeHeat = Config.Bind("Flames", "Turbofan flame colour", 0f, new ConfigDescription("0 is the orange of the stock fighters. Higher shifts the colour.", new AcceptableValueRange<float>(0f, 2f)));
            OrangeGlow = Config.Bind("Flames", "Turbofan flame brightness", 90f, new ConfigDescription("Stock fighters use 40 to 80.", new AcceptableValueRange<float>(5f, 1000f)));
            BlueGlow = Config.Bind("Ramjet flame", "Glow", 1f, new ConfigDescription("Higher is brighter.", new AcceptableValueRange<float>(.2f, 4f)));
            RamLength = Config.Bind("Ramjet flame", "Length", 1f, new ConfigDescription("1 is about 13 metres at full afterburner.", new AcceptableValueRange<float>(.4f, 2.5f)));
            TipLift = Config.Bind("Wing tips", "Extra lift when folded", 60f, new ConfigDescription("Square metres of extra lifting area, from the shockwave caught under the wing. Builds up between Mach 1.5 and 2.5.", new AcceptableValueRange<float>(0f, 150f)));
            TipSave = Config.Bind("Wing tips", "Drag saved when folded", .5f, new ConfigDescription("0.5 halves the drag of the airframe. Builds up between Mach 2.5 and 3.5.", new AcceptableValueRange<float>(0f, .8f)));
            TipDrag = Config.Bind("Wing tips", "Extra drag when flat", 1.5f, new ConfigDescription("1.5 is two and a half times the drag. Builds up between Mach 2.5 and 3.5.", new AcceptableValueRange<float>(0f, 4f)));
            Solid = Config.Bind("Wing tips", "Solid outer wings", true, "Makes the folding part of each wing one solid piece with the rest of the wing, so it does not bend or wobble. Turning this off takes effect the next time you spawn.");
            FastDrag = Config.Bind("Drag", "High-speed drag", 1f, new ConfigDescription("Extra air drag above Mach 2.6, and more of it when the engines are throttled back or out. 1 tops out near Mach 4.6 at 22,500 m and Mach 4.8 at 24,000 to 26,000 m.", new AcceptableValueRange<float>(0f, 3f)));
            TurnDrag = Config.Bind("Drag", "Turning drag", 1f, new ConfigDescription("How much speed hard turns cost. It grows with the square of the g.", new AcceptableValueRange<float>(0f, 3f)));
            SkinHeat = Config.Bind("Heat", "Heat from speed", 1f, new ConfigDescription("Air friction heats the airframe above Mach 1, so flares work less well against heat-seeking missiles. 1 doubles the heat of full afterburner near Mach 4.6. It builds up over about half a minute and takes about a minute to cool. 0 turns it off.", new AcceptableValueRange<float>(0f, 3f)));
            HeatSense = Config.Bind("Heat", "Heat sensor range", 1f, new ConfigDescription("Passive heat sensor in the nose. Finds enemy aircraft ahead of you by their engine heat, even with their radar off. 1 is about 25 to 45 km for a fighter at full power and up to 57 km in afterburner. Very high speed heats your own nose and shortens it. 0 turns it off.", new AcceptableValueRange<float>(0f, 2f)));
            HeatSeen = Config.Bind("Heat", "Enemies spot you by heat", 1f, new ConfigDescription("Once air friction has heated you up, enemy fighters (FS-12, FS-20 and KR-67) with their nose within 60 degrees of you can spot you without radar. 1 is about 11 km at Mach 3.5, 18 km at Mach 4 and 23 km at Mach 4.5; up to Mach 3 you stay hidden. 0 turns it off.", new AcceptableValueRange<float>(0f, 2f)));
            Soft = Config.Bind("Landing gear", "Drag on soft ground", 1f, new ConfigDescription("How hard it is to roll on grass and dirt. It grows with weight, so a full aircraft bogs down far more than an empty one. Runways are not affected. Works while you taxi.", new AcceptableValueRange<float>(.2f, 4f)));
            RamStart = Config.Bind("Ramjet", "Lights at Mach", 2f, "Where the fuel and flames begin to change over. The thrust itself is part of the aircraft and does not change with this.");
            RamFull = Config.Bind("Ramjet", "Fully on ramjet at Mach", 3f, "Where the change-over is complete.");
            DryFuel = Config.Bind("Ramjet", "Turbofan fuel per engine", 1.7f, "kg a second at full throttle, without afterburner.");
            RamFuel = Config.Bind("Ramjet", "Ramjet fuel per engine", 4.2f, "kg a second at full throttle, without afterburner.");
            Message = Config.Bind("Ramjet", "Show a message when they light", true, "");
            Test = Config.Bind("Ramjet", "Test the ramjets on the ground", false, "Shows the ramjet flames, vents and ramps at any speed so you can look at them. The thrust does not change. Goes back off when the game restarts."); Test.Value = false;
            Log_ = Config.Bind("Flight record", "Write a flight record", false, "Writes one line a second about your own flight to BepInEx/SB31_Wraith_flight.txt. Only useful for finding faults.");
            See.Settings(Config);
            var h = new Harmony("sb31.wraith.helper"); int n = 0;
            n += Patch(h, () => AccessTools.Method(typeof(Aircraft), "Awake"), nameof(AfterAircraftAwake), "engines and camera");
            n += Patch(h, () => AccessTools.Method(AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalSpeedGauge"), "Initialize"), nameof(AfterGauge), "overspeed warning");
            n += Patch(h, ListOrder, nameof(AfterCompare), "hangar list order");
            var flat3d = AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalWingAngleGauge");
            n += Look(h, () => AccessTools.Method(typeof(StatusDisplay), "Initialize"), nameof(Screens.BeforeStatus), null, "damage picture");
            n += Look(h, () => AccessTools.Method(typeof(TacScreen), "Initialize"), null, nameof(Screens.AfterScreen), "cockpit screen");
            n += Look(h, () => AccessTools.Method(typeof(WingAngleGauge), "Initialize"), nameof(Screens.BeforeGauge), null, "wing tip gauge");
            n += Look(h, () => AccessTools.Method(typeof(WingAngleGauge), "Refresh"), null, nameof(Screens.AfterRefresh), "wing tip gauge movement");
            n += Look(h, () => AccessTools.Method(flat3d, "Initialize"), nameof(Screens.Before3D), null, "3D wing tip gauge");
            n += Look(h, () => AccessTools.Method(flat3d, "Refresh"), nameof(Screens.Before3DRefresh), nameof(Screens.After3DRefresh), "3D wing tip gauge movement");
            n += Look(h, () => AccessTools.Method(typeof(IRFlare), "LaunchFlare"), null, nameof(Screens.AfterFlare), "flare position");
            n += Look(h, () => AccessTools.Method(typeof(AircraftSelectionMenu), "DisplayInfo"), null, nameof(Screens.AfterInfo), "camera details in the hangar");
            n += Patch(h, () => AccessTools.Method(AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalFuelGauge"), "Refresh"), nameof(AfterFuel), "fuel number");
            try { h.Patch(AccessTools.Method(AccessTools.Inner(typeof(NavLights), "NavLight"), "NavLight_OnSetGear"), prefix: new HarmonyMethod(typeof(Helper), nameof(BeforeLights))); n++; } catch (Exception e) { Say.LogWarning("light delay not active: " + e.Message); }
            try { h.Patch(AccessTools.Method(typeof(Aircraft), "CmdToggleIgnition"), prefix: new HarmonyMethod(typeof(Helper), nameof(BeforeSwitch))); n++; } catch (Exception e) { Say.LogWarning("engine switch note not active: " + e.Message); }
            try { h.Patch(AccessTools.Method(typeof(AeroPart), "OnCollisionEnter"), prefix: new HarmonyMethod(typeof(Helper), nameof(BeforeTouch))); h.Patch(AccessTools.Method(typeof(UnitPart), "TakeDamage"), prefix: new HarmonyMethod(typeof(Helper), nameof(BeforeHurt))); n++; } catch (Exception e) { Say.LogWarning("record of hits not active: " + e.Message); }
            n += Look(h, () => AccessTools.Method(typeof(PylonIndicator), "UpdateImages"), null, nameof(Screens.AfterPylons), "belly camera on the weapon page");
            n += Patch(h, WeaponOrder, nameof(AfterWeaponOrder), "order of the big bombs in the weapon menu");
            try { h.Patch(AccessTools.Method(typeof(Shockwave), "Start"), prefix: new HarmonyMethod(typeof(Helper), nameof(BeforeWave))); n++; } catch (Exception e) { Say.LogWarning("shock wave on the ground not active: " + e.Message); }
            n += Patch(h, () => AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"), nameof(AfterLivery), "dark canopy glass");
            // a nuclear blast lists everything it can hit, but the game only keeps room for 4096 things; past that, some targets in range would be left out
            try { var room = AccessTools.Field(typeof(Shockwave), "colliderBuffer"); room.SetValue(null, new Collider[32768]); if (((Collider[])room.GetValue(null)).Length != 32768) throw new Exception("the list kept its size"); n++; } catch (Exception e) { Say.LogWarning("room for big blasts not active: " + e.Message); }
            Say.LogInfo("ready, " + n + " of 20 parts active");
        }

        // one part failing after a game update must not take the others with it
        static int Patch(Harmony h, Func<MethodBase> find, string post, string what)
        {
            try { var m = find(); if (m == null) throw new Exception("game code not found"); h.Patch(m, postfix: new HarmonyMethod(typeof(Helper), post)); return 1; }
            catch (Exception e) { Say.LogWarning(what + " not active: " + e.Message); return 0; }
        }

        static int Look(Harmony h, Func<MethodBase> find, string pre, string post, string what)
        {
            try { var m = find(); if (m == null) throw new Exception("game code not found"); h.Patch(m, prefix: pre == null ? null : new HarmonyMethod(typeof(Screens), pre), postfix: post == null ? null : new HarmonyMethod(typeof(Screens), post)); return 1; }
            catch (Exception e) { Say.LogWarning(what + " not active: " + e.Message); return 0; }
        }

        // the weapon menu sorts by name, which would put the two big bombs ahead of the smaller nuclear ones; they belong right after them, by size
        static MethodBase WeaponOrder() => typeof(WeaponSelector).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public).SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            .FirstOrDefault(m => m.ReturnType == typeof(int) && m.Name.Contains("PopulateOptions") && m.GetParameters().Length == 2 && m.GetParameters().All(p => p.ParameterType == typeof(WeaponMount)));
        static string OrderName(WeaponMount m) { var s = m == null ? null : m.mountName; return s == "GPO-2N (500kt)" ? "GPO-N (250kt) x9 a" : s == "GPO-4N (1Mt)" ? "GPO-N (250kt) x9 b" : s ?? ""; }
        static void AfterWeaponOrder(ref int __result, object[] __args)
        {
            if (!(__args[0] is WeaponMount x) || !(__args[1] is WeaponMount y)) return;
            string a = OrderName(x), b = OrderName(y); if (a != x.mountName || b != y.mountName) __result = a.CompareTo(b);
        }

        // the big bombs' shock wave over the ground takes every setting from the game's own 250 kt explosion; if that cannot be found, it is left out rather than shown broken
        static UnityEngine.Rendering.Universal.DecalProjector groundWave;
        static UnityEngine.Rendering.Universal.DecalProjector Ground(Shockwave w) { var g = AccessTools.Field(typeof(Shockwave), "groundDecal").GetValue(w) as GameObject; return g != null ? g.GetComponent<UnityEngine.Rendering.Universal.DecalProjector>() : null; }
        static bool Sound(UnityEngine.Rendering.Universal.DecalProjector d) => d != null && d.material != null && d.material.shader != null && d.material.shader.isSupported && d.material.HasProperty(AccessTools.Field(typeof(Shockwave), "id_opacity").GetValue(null) is int id ? id : 0);
        static void BeforeWave(Shockwave __instance)
        {
            if (__instance == null || !__instance.name.StartsWith("SB31_")) return;
            try
            {
                var mine = Ground(__instance); if (mine == null) return;
                if (groundWave == null) groundWave = Resources.FindObjectsOfTypeAll<Shockwave>().Where(w => w != null && w.name.StartsWith("explosion_250kt")).Select(Ground).FirstOrDefault(Sound);
                if (groundWave != null)
                {
                    mine.material = groundWave.material; mine.drawDistance = groundWave.drawDistance; mine.fadeScale = groundWave.fadeScale; mine.startAngleFade = groundWave.startAngleFade; mine.endAngleFade = groundWave.endAngleFade;
                    mine.uvScale = groundWave.uvScale; mine.uvBias = groundWave.uvBias; mine.renderingLayerMask = groundWave.renderingLayerMask; mine.scaleMode = groundWave.scaleMode; mine.pivot = groundWave.pivot; mine.fadeFactor = groundWave.fadeFactor;
                }
                bool good = Sound(mine); if (!good) mine.enabled = false;
                Say.LogInfo("ground shock wave of " + __instance.name + (groundWave != null ? " set up like the 250 kt one" : good ? " uses its own picture" : " left out") + ", seen from " + (mine.drawDistance / 1000f).ToString("F0") + " km");
            }
            catch (Exception e) { Say.LogWarning("ground shock wave: " + e.Message); }
        }

        static MethodBase ListOrder() => typeof(AircraftSelectionMenu).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public).SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            .FirstOrDefault(m => m.ReturnType == typeof(int) && m.Name.Contains("Refresh") && m.GetParameters().Length == 2 && m.GetParameters().All(p => p.ParameterType == typeof(AircraftDefinition)));

        // for the flight record: what touched the plane, and what hurt it
        static Systems Mine(UnitPart p) { var a = p != null ? p.parentUnit as Aircraft : null; return a != null && a.definition != null && a.definition.jsonKey == Key && GameManager.IsLocalAircraft(a) ? a.GetComponent<Systems>() : null; }
        static void BeforeTouch(AeroPart __instance, Collision collision)
        {
            try { var s = Mine(__instance); if (s == null || collision == null || collision.collider == null) return; var other = collision.collider.GetComponentInParent<UnitPart>(); s.Hit("touched: " + __instance.name + " with " + (other != null && other.parentUnit == __instance.parentUnit ? "its own " + other.name : collision.collider.name + " of " + collision.collider.transform.root.name) + ", " + collision.relativeVelocity.magnitude.ToString("F1") + " m/s, push " + (collision.impulse.magnitude / 1000f).ToString("F0") + " kNs"); } catch { }
        }
        static void BeforeHurt(UnitPart __instance, float pierceDamage, float blastDamage, float amountAffected, float fireDamage, float impactDamage, PersistentID dealerID)
        {
            try { var s = Mine(__instance); if (s == null || pierceDamage + blastDamage * amountAffected + fireDamage + impactDamage < 1f) return; s.Hit(FormattableString.Invariant($"hurt: {__instance.name}, pierce {pierceDamage:F0}, blast {blastDamage:F0} x {amountAffected:F2}, fire {fireDamage:F0}, impact {impactDamage:F0}, from {(UnitRegistry.TryGetUnit(dealerID, out var u) && u != null ? u.unitName : "nobody")}")); } catch { }
        }

        // the engine switch is a toggle several things in the game can press: note which one it was
        static void BeforeSwitch(Aircraft __instance)
        {
            if (__instance == null || __instance.definition == null || __instance.definition.jsonKey != Key) return; var who = "unknown";
            foreach (var f in new System.Diagnostics.StackTrace().GetFrames()) { var t = f.GetMethod()?.DeclaringType?.FullName ?? ""; if (t.StartsWith("PilotPlayerState")) { who = "Toggle Engine key"; break; } if (t.StartsWith("RadialMenu")) { who = "radial menu"; break; } if (t.StartsWith("BootHandler")) { who = "start-up"; break; } }
            var s = __instance.GetComponent<Systems>(); if (s != null) s.Switched(who);
        }

        static void AfterAircraftAwake(Aircraft __instance)
        {
            if (__instance != null && __instance.definition != null && __instance.definition.jsonKey == Key && __instance.GetComponent<Systems>() == null) __instance.gameObject.AddComponent<Systems>();
        }

        static void AfterGauge(object __instance, Aircraft aircraft)
        {
            if (aircraft == null || aircraft.definition == null || aircraft.definition.jsonKey != Key) return;
            AccessTools.Field(__instance.GetType(), "overspeedThreshold").SetValue(__instance, 1540f);
        }

        // the number beside the fuel arc only changes when two of the game's timers happen to line up, so it can stand still for minutes while the arc and the tanks run down
        static FieldInfo shownFuel; static MethodInfo writeFuel;
        static void AfterFuel(object __instance)
        {
            var a = AccessTools.Field(__instance.GetType(), "aircraft").GetValue(__instance) as Aircraft; if (a == null || a.disabled || a.definition == null || a.definition.jsonKey != Key) return;
            if (shownFuel == null) { shownFuel = AccessTools.Field(__instance.GetType(), "lastFuelPercent"); writeFuel = AccessTools.Method(__instance.GetType(), "UpdateFuelGauge"); }
            if ((int)shownFuel.GetValue(__instance) != Mathf.RoundToInt(Mathf.Clamp01(a.GetFuelLevel()) * 100f)) writeFuel.Invoke(__instance, new object[] { true });
        }

        // the lights stay on until five seconds after the wheels are up; only the landing light goes out with its leg, or it would shine through the closed doors. On the way down it waits
        // until the leg is locked: it casts no shadows, and while the leg swings out it points up through the floor and lights the whole cockpit
        static bool BeforeLights(object __instance)
        {
            var t = __instance.GetType(); var a = AccessTools.Field(t, "aircraft").GetValue(__instance) as Aircraft; if (a == null || a.definition == null || a.definition.jsonKey != Key || a.GetComponent<Systems>() == null) return true;
            bool lowering = a.gearState == LandingGear.GearState.Extending; if (!lowering && a.gearState != LandingGear.GearState.Retracting && a.gearState != LandingGear.GearState.LockedRetracted) return true;
            var lit = AccessTools.Field(t, "objects").GetValue(__instance) as GameObject[]; if (lit == null || lit.Length == 0 || lit[0] == null || !lit[0].name.StartsWith("gearlight")) return lowering;
            foreach (var g in lit) if (g != null) g.SetActive(false);
            var r = AccessTools.Field(t, "renderer").GetValue(__instance) as Renderer; if (r != null) r.material = AccessTools.Field(t, "baseMaterial").GetValue(__instance) as Material;
            return false;
        }

        // the two dark skins get smoked bronze canopy glass, every other skin keeps the gold; the far-away model has its glass painted in one spot of a shared colour chart
        static Material goldGlass, smokedGlass, goldFar, smokedFar;
        static void AfterLivery(LiveryBehaviour __instance, LiveryData livery)
        {
            try
            {
                var a = AccessTools.Field(typeof(LiveryBehaviour), "aircraft").GetValue(__instance) as Aircraft; if (a == null || livery == null || a.definition == null || a.definition.jsonKey != Key) return;
                bool dark = livery.Texture != null && (livery.Texture.name == "Wraith_Skin_Color" || livery.Texture.name == "Wraith_Skin_Revenant");
                var own = a.GetComponent<Systems>(); if (own != null) own.Dark = dark; else Tint(a.GetComponentsInChildren<Renderer>(true), dark);
            }
            catch (Exception e) { Say.LogWarning("canopy glass keeps its gold tint: " + e.Message); }
        }

        internal static int Tint(IEnumerable<Renderer> where, bool dark)
        {
            int done = 0;
            foreach (var r in where)
            {
                if (r == null) continue;
                var all = r.sharedMaterials; bool changed = false; MeshFilter shape = null;
                for (int i = 0; i < all.Length; i++)
                {
                    var m = all[i]; if (m == null) continue; bool near = m.name.StartsWith("Wraith_glass"), smoked = m.name.Contains("_smoked");
                    if (!near) { if (!m.name.StartsWith("Wraith_parts")) continue; if (shape == null) shape = r.GetComponent<MeshFilter>(); if (shape == null || shape.sharedMesh == null || !shape.sharedMesh.name.Contains("lod_cockpit")) continue; }
                    if (smoked == dark) continue;
                    if (near) { if (dark) { goldGlass = m; if (smokedGlass == null) smokedGlass = Smoke(m, "Texture2D_15033af04b7f42909945f09cd1b851a9", 0, 0, 64); } var to = dark ? smokedGlass : goldGlass; if (to != null) { all[i] = to; changed = true; } }
                    else { if (dark) { goldFar = m; if (smokedFar == null) smokedFar = Smoke(m, "_BaseMap", 48, 24, 8); } var to = dark ? smokedFar : goldFar; if (to != null) { all[i] = to; changed = true; } }
                }
                if (changed) { r.sharedMaterials = all; done++; }
            }
            return done;
        }

        // a copy of a material with one square of its picture made dark bronze
        static Material Smoke(Material from, string picture, int x, int y, int size)
        {
            var old = from.HasProperty(picture) ? from.GetTexture(picture) as Texture2D : null; if (old == null) throw new Exception("no picture on " + from.name);
            var rt = RenderTexture.GetTemporary(old.width, old.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active;
            Graphics.Blit(old, rt); RenderTexture.active = rt;
            var now = new Texture2D(old.width, old.height, TextureFormat.RGBA32, false) { name = old.name + "_smoked", filterMode = old.filterMode, wrapMode = old.wrapMode, hideFlags = HideFlags.DontUnloadUnusedAsset };
            now.ReadPixels(new Rect(0, 0, old.width, old.height), 0, 0); RenderTexture.active = before; RenderTexture.ReleaseTemporary(rt);
            var c = now.GetPixels32(); int w = now.width; for (int j = y; j < Mathf.Min(y + size, now.height); j++) for (int i = x; i < Mathf.Min(x + size, w); i++) { var o = c[j * w + i]; c[j * w + i] = new Color32((byte)(o.r * .34f), (byte)(o.g * .37f), (byte)(o.b * .48f), o.a); }
            now.SetPixels32(c); now.Apply(false, true);
            var m = new Material(from) { name = from.name.Replace(" (Instance)", "") + "_smoked", hideFlags = HideFlags.DontUnloadUnusedAsset }; m.SetTexture(picture, now); return m;
        }

        // the list is sorted by rank; the Wraith (rank 5) goes in front of the other rank 5 aircraft, right behind rank 4
        static void AfterCompare(object[] __args, ref int __result)
        {
            var a = __args[0] as AircraftDefinition; var b = __args[1] as AircraftDefinition; if (a == null || b == null) return;
            bool wa = a.jsonKey == Key, wb = b.jsonKey == Key; if (wa == wb || a.aircraftParameters == null || b.aircraftParameters == null) return;
            int sign = __result != 0 && a.aircraftParameters.rankRequired != b.aircraftParameters.rankRequired ? Math.Sign(__result) * Math.Sign(a.aircraftParameters.rankRequired.CompareTo(b.aircraftParameters.rankRequired)) : 1;
            float ra = a.aircraftParameters.rankRequired - (wa ? .5f : 0f), rb = b.aircraftParameters.rankRequired - (wb ? .5f : 0f); __result = sign * ra.CompareTo(rb);
        }
    }

    public class Systems : MonoBehaviour
    {
        static readonly FieldInfo FuelMax = AccessTools.Field(typeof(Turbofan), "fuelConsumptionMax"), Burners = AccessTools.Field(typeof(JetNozzle), "afterburners"), SightRange = AccessTools.Field(typeof(TargetDetector), "visualRange"), Zoom = AccessTools.Field(typeof(TargetDetector), "magnification");
        FieldInfo heat, glow, from; Aircraft plane; Turbofan[] fans; readonly List<object> burners = new List<object>(); readonly List<KeyValuePair<Transform, Vector3>> flames = new List<KeyValuePair<Transform, Vector3>>();
        TargetDetector eyes; float eyeRange, eyeZoom, ram, next, look; bool lit; int cam = -1;

        // must run as soon as the plane is made: a moment later the game sets every part loose from the aircraft, and nothing below it can be found any more
        void Awake() { plane = GetComponent<Aircraft>(); Gather(); }

        T[] All<T>() where T : Component      // on the aircraft, or on any part that has already been set loose from it
        {
            var l = new List<T>(GetComponentsInChildren<T>(true)); if (plane.partLookup != null) foreach (var p in plane.partLookup) if (p != null && p.transform.root != transform.root) foreach (var c in p.GetComponentsInChildren<T>(true)) if (!l.Contains(c)) l.Add(c); return l.ToArray();
        }

        void Gather()
        {
            try
            {
                fans = All<Turbofan>(); burners.Clear(); flames.Clear(); slats.Clear(); ramps.Clear(); spin.Clear(); rams.Clear(); hurt = null; off = null;
                foreach (var n in All<JetNozzle>()) { foreach (var b in (Array)Burners.GetValue(n)) burners.Add(b); if (!cold.ContainsKey(n)) cold.Add(n, new Vector2((float)HeatLow.GetValue(n), (float)HeatHigh.GetValue(n))); }
                if (burners.Count > 0) { var t = burners[0].GetType(); heat = AccessTools.Field(t, "temperature"); glow = AccessTools.Field(t, "flameBrightness"); from = AccessTools.Field(t, "throttleStart"); }
                things = All<Transform>(); panes = null; foreach (var t in things) if (t.name.StartsWith("flameMount")) flames.Add(new KeyValuePair<Transform, Vector3>(t, t.localScale));
                eyes = All<TargetDetector>().FirstOrDefault(d => d.GetType() == typeof(TargetDetector));
                if (eyes != null) { eyeRange = (float)SightRange.GetValue(eyes); eyeZoom = (float)Zoom.GetValue(eyes); }
                Flames(); legs = All<LandingGear>(); broken = new bool[legs.Length]; parts = All<UnitPart>();
                if (burners.Count > 0) Engines(); Parts(); See.Join(plane, things);
                Helper.Say.LogInfo($"plane found: {fans.Length} engines, {blue.Count} ramjet flames, {burners.Count} afterburners, {flames.Count} flames, {slats.Count} vents, {ramps.Count} ramps, {spin.Count} fans, {parts.Length} parts, eyes {(eyes != null ? "yes" : "no")}");
            }
            catch (Exception e) { Helper.Say.LogError(e); enabled = false; }
        }
        Transform[] things; float again;

        void Update()
        {
            if (fans.Length == 0 && Time.time > again) { again = Time.time + 2f; Gather(); }
            Animate(); Glass();
            if (Time.time < next) return; next = Time.time + .05f;
            float mach = plane.speed / Mathf.Max(1f, LevelInfo.GetSpeedOfSound(plane.transform.position.y - Datum.originPosition.y));
            ram = Mathf.MoveTowards(ram, !plane.Ignition ? 0f : Helper.Test.Value && GameManager.IsLocalAircraft(plane) ? 1f : Mathf.InverseLerp(Helper.Fair(plane, Helper.RamStart), Mathf.Max(Helper.Fair(plane, Helper.RamStart) + .05f, Helper.Fair(plane, Helper.RamFull)), mach), .025f);
            Engines(); Tyres();
            // lit right at the start speed; out a little below it, so holding that speed does not switch them on and off
            if (!lit && ram > .01f) { lit = true; Tell("Ramjets lit"); } else if (lit && ram <= 0f && (!plane.Ignition || mach < Helper.Fair(plane, Helper.RamStart) - .06f)) { lit = false; Tell("Back on turbofans"); }
            Signature(); Shockwave(mach); Skin(mach);
            Lights();
            if (Time.time > look) { look = Time.time + 1f; Camera_(); Watch(); Record(mach); try { Heat(); } catch (Exception e) { if (!heatTold) { heatTold = true; Helper.Say.LogWarning("heat sensor: " + e); } } }
        }

        // ---------------------------------------------------------------- heat from air friction
        // Heat-seekers weigh the heat of the nozzle they follow against every flare they see: the hotter it is, the more flares it takes. The game only counts the engines,
        // so this adds the airframe on top, following the way air friction grows with speed. The metal takes time to heat and longer to cool.
        static readonly FieldInfo HeatLow = AccessTools.Field(typeof(JetNozzle), "IRMin"), HeatHigh = AccessTools.Field(typeof(JetNozzle), "IRMax");
        readonly Dictionary<JetNozzle, Vector2> cold = new Dictionary<JetNozzle, Vector2>(); float skin, skinAt;
        void Skin(float mach)
        {
            float gone = skinAt > 0f ? Mathf.Clamp(Time.time - skinAt, 0f, 1f) : 0f; skinAt = Time.time; float goal = .33f * Mathf.Max(0f, mach * mach - 1f);
            skin = Mathf.Lerp(skin, goal, 1f - Mathf.Exp(-gone / (goal > skin ? 15f : 30f)));
            foreach (var n in cold) if (n.Key != null) { HeatLow.SetValue(n.Key, n.Value.x + skin * Helper.Fair(plane, Helper.SkinHeat)); HeatHigh.SetValue(n.Key, n.Value.y + skin * Helper.Fair(plane, Helper.SkinHeat)); }
        }

        // ---------------------------------------------------------------- finding others by their heat, and being found by it
        // Both work the way the game's own passive radar tracker does: the machine that runs the match reports the position to the side that saw it, and the contact fades a few seconds after it is lost.
        static readonly FieldInfo Sources = AccessTools.Field(typeof(Unit), "IRSources"); bool heatTold, spotted; UnitPart sensor; float spottedAt = -999f; readonly HashSet<PersistentID> warm = new HashSet<PersistentID>();
        public const float Reach = 10000f, Farthest = 60000f, Cone = 60f; static readonly HashSet<string> Hunters = new HashSet<string> { "Fighter1", "SmallFighter1", "Multirole1" };      // FS-12 Revoker, FS-20 Vortex, KR-67 Ifrit: the only ones that would carry a heat sensor
        void Heat()
        {
            bool mine = GameManager.IsLocalAircraft(plane); var side = plane.NetworkHQ; if (side == null || plane.disabled || !plane.IsServer && !mine) return;
            var at = plane.transform.position; if (sensor == null) sensor = parts.FirstOrDefault(x => x != null && x.name == "nose"); bool works = sensor != null && !sensor.IsDetached() && Helper.Fair(plane, Helper.HeatSense) > 0f;
            float hot = skin * Helper.Fair(plane, Helper.SkinHeat);
            float sees = 1f / (1f + hot * .15f);                                                             // its own hot skin blinds the sensor a little
            float seen = hot < 2.9f ? 0f : Mathf.Min(30000f, 12500f * Mathf.Sqrt(hot - 2.9f)) * Helper.Fair(plane, Helper.HeatSeen);      // nothing up to Mach 3, 18 km at Mach 4, 23 km at Mach 4.5, 28 km at Mach 5: never further than a ground radar sees it with folded tips
            bool now = false;
            foreach (var other in UnitRegistry.allAircraft)
            {
                if (other == null || other == plane || other.disabled || other.NetworkHQ == null || other.NetworkHQ == side) continue;
                var to = other.transform.position - at; float far = to.magnitude; if (far > Farthest * 2f || far < 1f) continue; bool? clear = null;
                bool Clear() { if (clear == null) clear = !Physics.Linecast(at, other.transform.position, PhysicsLayers.StaticsMask); return clear.Value; }
                if (works && Vector3.Angle(plane.transform.forward, to) < Cone && far < Mathf.Min(Farthest, Reach * Mathf.Sqrt(Glow(other, to / far))) * Helper.Fair(plane, Helper.HeatSense) * sees && Clear())
                {
                    if (warm.Add(other.persistentID) && mine) notes.Append("  heat sensor found: " + other.definition.unitName + " at " + (far / 1000f).ToString("F0") + " km\n");
                    if (plane.IsServer) side.CmdUpdateTrackingInfo(other.persistentID);
                }
                if (far < seen && other.definition != null && Hunters.Contains(other.definition.jsonKey) && Vector3.Angle(other.transform.forward, -to) < Cone && Clear()) { now = true; if (plane.IsServer) other.NetworkHQ.CmdUpdateTrackingInfo(plane.persistentID); }
            }
            if (now) { if (!spotted && Time.time - spottedAt > 20f) { Tell("Spotted by heat"); if (mine) notes.Append("  spotted by heat, skin heat " + hot.ToString("F1") + "\n"); } spottedAt = Time.time; }
            spotted = now;
        }

        // the hottest engine as it looks from here, with the same weighting the game's missiles use: brightest from behind, half of that from the front
        static float Glow(Unit u, Vector3 look)
        {
            float best = 0f; if (!(Sources.GetValue(u) is List<IRSource> all)) return 0f;
            foreach (var h in all) { if (h == null || h.flare || h.transform == null) continue; float d = Vector3.Dot(h.transform.forward, look); best = Mathf.Max(best, h.intensity * (1f + (d > 0f ? 2f * d : -.5f * d))); }
            return best;
        }

        // ---------------------------------------------------------------- flight record, one line a second while you fly it: BepInEx/SB31_Wraith_flight.txt
        static readonly string LogFile = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "SB31_Wraith_flight.txt"); static bool fresh = true;
        bool opened; SwingWingController wings; LandingGear[] legs; bool[] broken; readonly System.Text.StringBuilder notes = new System.Text.StringBuilder(); int lines; float topMach;
        void Record(float mach)
        {
            try
            {
                if (!Helper.Log_.Value) { notes.Length = 0; return; } if (!GameManager.IsLocalAircraft(plane)) return;
                if (wings == null) wings = GetComponent<SwingWingController>();
                if (!opened) { opened = true; System.IO.File.AppendAllText(LogFile, (fresh ? "" : "\n") + "SB-31 Wraith flight, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\ntime  alt_m  kmh  mach  throttle  thrust_kN  mass_kg  fuel  ramjet  tips_wanted  tips_deg  vents  gear  rcs  engines  g  tip_bend  nose_bend  aoa  tip_lift  added_drag  inner_bend  skin_heat\n"); fresh = false; }
                for (int i = 0; i < legs.Length; i++) if (!broken[i] && legs[i] != null && !legs[i].enabled && plane.gearState == LandingGear.GearState.LockedExtended) { broken[i] = true; notes.Append("  leg broke or stopped: " + legs[i].name + " at " + (plane.speed * 3.6f).ToString("F0") + " km/h\n"); }
                if (hurt == null) { hurt = parts.Select(x => x.hitPoints).ToArray(); }
                for (int i = 0; i < parts.Length; i++) if (parts[i] != null && parts[i].hitPoints < hurt[i] - .5f) { notes.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "  damage: {0} {1:F0} to {2:F0}, up to {3:F1} g\n", parts[i].name, hurt[i], parts[i].hitPoints, hardest / 9.81f); hurt[i] = parts[i].hitPoints; }
                if (off == null) off = new bool[parts.Length];
                for (int i = 0; i < parts.Length; i++) if (!off[i] && (parts[i] == null || parts[i].IsDetached())) { off[i] = true; notes.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "  came off: {0}, health {1:F0}, up to {2:F1} g\n", parts[i] != null ? parts[i].name : "a destroyed part", parts[i] != null ? parts[i].hitPoints : hurt[i], hardest / 9.81f); }
                float folded = wings != null ? wings.GetWingAngle() : 0f;
                if (!measured && folded < .1f) { measured = true; tip = parts.FirstOrDefault(x => x.name == "wing2_L"); front = parts.FirstOrDefault(x => x.name == "nose"); inner = parts.FirstOrDefault(x => x.name == "wing1_L"); var root = Quaternion.Inverse(plane.transform.rotation); if (tip != null) tipRest = root * tip.transform.rotation; if (front != null) frontRest = root * front.transform.rotation; if (inner != null) innerRest = root * inner.transform.rotation; }
                var c = plane.GetInputs(); float kn = 0; foreach (var f in fans) if (f != null) kn += f.GetThrust() / 1000f; topMach = Mathf.Max(topMach, mach);
                notes.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:F0}  {1:F0}  {2:F0}  {3:F2}  {4:F2}  {5:F0}  {6:F0}  {7:F2}  {8:F2}  {9:F2}  {10:F1}  {11:F2}  {12}  {13:F4}  {14}  {15:F1}  {16:F1}  {17:F1}  {18:F2}  {19:F2}  {20:F1}  {21:F1}  {22:F1}\n", Time.timeSinceLevelLoad, plane.transform.position.y - Datum.originPosition.y, plane.speed * 3.6f, mach, c.throttle, kn, plane.GetMass(), plane.GetFuelLevel(), ram, c.customAxis1, wings != null ? wings.GetWingAngle() : -1f, slats.Count > 0 ? slats[0].amount : -1f, plane.gearState, plane.RCS, plane.Ignition ? "on" : "OFF", hardest / 9.81f, measured ? Bend(tip, tipRest, folded) : -1f, measured ? Bend(front, frontRest, 0f) : -1f, Aoa(), liftOn, slowing, measured ? Bend(inner, innerRest, 0f) : -1f, skin * Helper.Fair(plane, Helper.SkinHeat)); hardest = 0f;
                if (++lines % 5 == 0) Flush();
            }
            catch (Exception e) { Helper.Say.LogWarning("flight record: " + e.Message); }
        }
        static readonly FieldInfo Works = AccessTools.Field(typeof(Turbofan), "operable"), Fuelled = AccessTools.Field(typeof(Turbofan), "hasFuel"), Thinnest = AccessTools.Field(typeof(Turbofan), "minDensity");
        int hits; float hitsUntil;
        public void Hit(string what) { if (Time.time > hitsUntil) { hitsUntil = Time.time + 1f; hits = 0; } if (++hits > 25) return; notes.Append("  ").Append(Time.timeSinceLevelLoad.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(what).Append('\n'); }
        string presser = "unknown", state = ""; public void Switched(string who) { presser = who; notes.Append("  engine switch pressed by: " + who + ", engines were " + (plane != null && plane.Ignition ? "on" : "off") + "\n"); }
        // how far the left tip and the nose are bent away from where they belong, for the flight record
        UnitPart tip, front, inner; Quaternion tipRest, frontRest, innerRest; bool measured;
        float Aoa() { if (plane.rb == null) return 0f; var v = plane.transform.InverseTransformDirection(plane.rb.linearVelocity); return v.sqrMagnitude < 100f ? 0f : Mathf.Atan2(-v.y, v.z) * Mathf.Rad2Deg; }
        float Bend(UnitPart p, Quaternion rest, float less) => p == null || p.IsDetached() ? -1f : Mathf.Abs(Quaternion.Angle(rest, Quaternion.Inverse(plane.transform.rotation) * p.transform.rotation) - less);
        // says so when the engines stop in the air, and why
        void Watch()
        {
            if (!GameManager.IsLocalAircraft(plane) || fans == null || fans.Length == 0) return; int dead = fans.Count(f => f == null || !(bool)Works.GetValue(f));
            string now = !plane.Ignition ? "Engines switched off (" + presser + ")" : dead == fans.Length ? "All engines destroyed" : plane.GetFuelLevel() <= 0f || fans.All(f => f == null || !(bool)Fuelled.GetValue(f)) ? "Engines out of fuel" : fans[0] != null && plane.airDensity <= (float)Thinnest.GetValue(fans[0]) ? "Engines out: air too thin" : dead > 0 ? dead + " engine" + (dead > 1 ? "s" : "") + " destroyed" : "running";
            if (now == state) return; bool first = state == ""; state = now; notes.Append("  engines: " + now + "\n"); if (!first && plane.radarAlt > 20f) Tell(now == "running" ? "Engines running" : now);
        }
        UnitPart[] parts; float[] hurt; bool[] off; float hardest; Vector3 before;
        void FixedUpdate()
        {
            var b = plane != null ? plane.rb : null; if (b == null) return; var pull = (b.linearVelocity - before) / Time.fixedDeltaTime - Physics.gravity; hardest = Mathf.Max(hardest, pull.magnitude); before = b.linearVelocity;
            try { Stiffen(); } catch (Exception e) { if (!weldTold) { weldTold = true; Helper.Say.LogWarning("outer wings: " + e); } }
            try { Slow(b, pull); } catch (Exception e) { if (!slowTold) { slowTold = true; Helper.Say.LogWarning("drag: " + e.Message); } }
        }

        // ---------------------------------------------------------------- stiff outer wings
        // The folding part of the wing hung on a hinge, and the game's physics could not pass the air loads through that chain of light parts, so it bent by up to 20 degrees.
        // The game can make a part solid with the one it sits on (it does so with whole planes far away). This does that with the outer wing, its tip and its flap: they become one body with the inner wing,
        // still turn with the hinge, and can still be shot off. The loads go on through the inner wing's own joints as before.
        static readonly FieldInfo Hinges = AccessTools.Field(typeof(AeroPart), "movingJoints"), Attach = AccessTools.Field(typeof(UnitPart), "attachInfo"), Strength = AccessTools.Field(AccessTools.Inner(typeof(UnitPart), "AttachInfo"), "Strength"), Easy = AccessTools.Field(typeof(Aircraft), "simplePhysics");
        class Side { public AeroPart inner, outer; public AeroPart[] all; public readonly List<AeroPart> solid = new List<AeroPart>(); }
        List<Side> sides; int calm; bool weldTold, weldSaid;
        static bool OwnBody(AeroPart p) => p != null && !p.IsDetached() && p.rb != null && p.rb.gameObject == p.gameObject;
        void Stiffen()
        {
            if (parts == null || !Helper.Solid.Value && (sides == null || sides.All(x => x.solid.Count == 0))) return;
            if (sides == null)
            {
                AeroPart P(string n) => parts.FirstOrDefault(x => x != null && x.name == n) as AeroPart; sides = new List<Side>();
                foreach (var l in new[] { "L", "R" }) { var x = new Side { inner = P("wing1_" + l), outer = P("wing2_" + l) }; x.all = new[] { x.outer, P("wingtip_" + l), P("aileron_" + l) }.Where(q => q != null).ToArray(); if (x.inner != null && x.outer != null) sides.Add(x); }
            }
            bool easy = (bool)Easy.GetValue(plane); calm = easy ? 0 : calm + 1;
            foreach (var x in sides)
            {
                // a piece that came off takes its weight along; the game takes that from the fuselage, where it never was
                for (int i = x.solid.Count - 1; i >= 0; i--) { var p = x.solid[i]; if (p != null && p.HasSimplePhysics() && !p.IsDetached()) continue; x.solid.RemoveAt(i); if (p == null || easy || !p.IsDetached()) continue; float m = p.GetMass(); if (x.inner != null && x.inner.rb != null && x.inner.rb.gameObject == x.inner.gameObject) x.inner.rb.mass = Mathf.Max(100f, x.inner.rb.mass - m); if (plane.rb != null) plane.rb.mass += m; }
                if (calm < 30 || !OwnBody(x.inner)) continue; var loose = x.all.Where(OwnBody).ToArray(); if (loose.Length == 0) continue;
                if (OwnBody(x.outer)) { var h = Hinges.GetValue(x.outer) as System.Collections.ICollection; if (h == null || h.Count == 0) continue; }      // the hinge has not been set up yet
                else if (!x.solid.Contains(x.outer)) continue;
                foreach (var p in loose) foreach (var j in p.GetComponents<Joint>()) DestroyImmediate(j);
                foreach (var p in loose) { var own = p.rb; p.rb = plane.rb; DestroyImmediate(own); }
                foreach (var p in loose)
                {
                    p.MergeWithParent(); p.rb = x.inner.rb; x.inner.rb.mass += p.GetMass(); x.solid.Add(p);
                    var a = Attach.GetValue(p); if ((float)Strength.GetValue(a) < 400000f) { Strength.SetValue(a, 400000f); Attach.SetValue(p, a); }      // or the first blast would take it off
                }
                x.inner.rb.WakeUp(); if (!weldSaid) { weldSaid = true; Helper.Say.LogInfo("outer wings are solid with the inner wings: " + string.Join(", ", loose.Select(q => q.name))); }
            }
        }

        // ---------------------------------------------------------------- drag
        // The stock drag falls away up high, so the plane ran past Mach 5 and then coasted for minutes. This adds what a real one has: shockwave drag that climbs with speed,
        // intakes that turn into air brakes when the engines are not swallowing the air, and hard turns that cost speed.
        // It slows every part of the plane by the same amount, like gravity does, so nothing pulls on the joints.
        static readonly AnimationCurve Fast = Line(2.6f, 0f, 3f, .7f, 3.5f, 1.6f, 4f, 2.8f, 4.4f, 4.6f, 4.7f, 5.2f, 5f, 5.6f, 5.3f, 8.5f, 6f, 12f);      // square metres
        static AnimationCurve Line(params float[] p) { var k = new Keyframe[p.Length / 2]; for (int i = 0; i < k.Length; i++) { float a = i > 0 ? (p[2 * i + 1] - p[2 * i - 1]) / (p[2 * i] - p[2 * i - 2]) : 0f, z = i < k.Length - 1 ? (p[2 * i + 3] - p[2 * i + 1]) / (p[2 * i + 2] - p[2 * i]) : 0f; k[i] = new Keyframe(p[2 * i], p[2 * i + 1], a, z); } return new AnimationCurve(k); }
        readonly List<Rigidbody> bodies = new List<Rigidbody>(); float bodyClock, turning = 1f, swallow = 1f, slowing; bool slowTold;
        void Slow(Rigidbody b, Vector3 pull)
        {
            slowing = 0f; if (!plane.LocalSim || parts == null || fans == null || plane.disabled || plane.radarAlt < 5f) { turning = 1f; return; }
            if (Time.time > bodyClock) { bodyClock = Time.time + .5f; bodies.Clear(); foreach (var p in parts) if (p != null && !p.IsDetached() && p.rb != null && !p.rb.isKinematic && !bodies.Contains(p.rb)) bodies.Add(p.rb); if (!bodies.Contains(b)) bodies.Add(b); }
            var v = b.linearVelocity; float speed = v.magnitude; if (speed < 80f) return;
            turning = Mathf.Lerp(turning, Mathf.Clamp(Mathf.Abs(Vector3.Dot(pull, b.rotation * Vector3.up)) / 9.81f, 1f, 7f), Time.fixedDeltaTime * 4f);
            int running = 0; foreach (var f in fans) if (f != null && plane.Ignition && (bool)Works.GetValue(f) && (bool)Fuelled.GetValue(f) && plane.airDensity > (float)Thinnest.GetValue(f)) running++;
            var c = plane.GetInputs(); float want = fans.Length == 0 ? 0f : (float)running / fans.Length * Mathf.InverseLerp(.15f, .6f, c != null ? c.throttle : 0f); swallow = Mathf.MoveTowards(swallow, want, Time.fixedDeltaTime * .7f);
            float mach = speed / Mathf.Max(1f, LevelInfo.GetSpeedOfSound(plane.transform.position.y - Datum.originPosition.y)), area = Fast.Evaluate(Mathf.Min(mach, 6f)) + (1f - swallow) * 2.6f * Mathf.InverseLerp(1.8f, 3f, mach);
            slowing = Helper.Fair(plane, Helper.FastDrag) * area * .5f * plane.airDensity * speed * speed / Mathf.Max(5000f, plane.GetMass()) + Helper.Fair(plane, Helper.TurnDrag) * .038f * 9.81f * (turning * turning - 1f);
            slowing = Mathf.Min(slowing, 25f); if (!(slowing > .001f)) return; var push = v * (-slowing / speed);
            foreach (var x in bodies) if (x != null) x.AddForce(push, ForceMode.Acceleration);
        }
        void Flush() { if (!Helper.Log_.Value) notes.Length = 0; if (notes.Length == 0) return; System.IO.File.AppendAllText(LogFile, notes.ToString()); notes.Length = 0; }
        void OnDestroy() { try { if (topMach > 0f) notes.Append("  fastest: Mach " + topMach.ToString("F2") + "\n"); Flush(); } catch { } }

        void Engines()
        {
            float fuel = Mathf.Lerp(Helper.Fair(plane, Helper.DryFuel), Helper.Fair(plane, Helper.RamFuel), ram), s = Mathf.SmoothStep(0f, 1f, ram);
            foreach (var f in fans) if (f != null) FuelMax.SetValue(f, fuel);
            // the normal orange flame fades out as the ramjets take over
            float t = Mathf.Lerp(.9f, .8f, s);
            foreach (var b in burners) { heat.SetValue(b, Helper.OrangeHeat.Value); glow.SetValue(b, Helper.OrangeGlow.Value * (1f - s)); from.SetValue(b, t); }
        }

        // ---------------------------------------------------------------- ramjet flame
        // Drawn by the plane's own shader (RamFlame.shader), since the game's paints anything thick orange. It follows the real afterburner: in with it, out with it.
        class Blue { public Renderer flame, pipe; public Material m; public Transform t; public Turbofan fan; public Texture warm; public Material pm; public bool cold; public float amount; public object burner; }
        readonly List<Blue> blue = new List<Blue>(); static readonly FieldInfo PipeR = AccessTools.Field(AccessTools.Inner(typeof(JetNozzle), "Afterburner"), "nozzleGlowRenderer");
        static readonly FieldInfo Burning = AccessTools.Field(AccessTools.Inner(typeof(JetNozzle), "Afterburner"), "afterburnerAmount");
        static Texture2D coldMap; static readonly int FlameId = Shader.PropertyToID("_WraithFlame"), Emit = Shader.PropertyToID("_EmissionColor"), EmitMap = Shader.PropertyToID("_EmissionMap");
        void Flames()
        {
            foreach (var x in blue) if (x.m != null) Destroy(x.m); blue.Clear();
            foreach (var n in All<JetNozzle>())
            {
                var id = n.name.Substring(n.name.Length - 1); var t = things.FirstOrDefault(x => x.name == "ramFlame" + id); var a = (Array)Burners.GetValue(n); if (t == null || a.Length == 0) continue;
                var r = t.GetComponent<Renderer>(); if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader.name != "SB31/RamFlame") { Helper.Say.LogWarning("ramjet flame: its own shader is missing"); continue; }
                var m = new Material(r.sharedMaterial) { name = "ramjet flame" }; m.SetVector(FlameId, Vector4.zero); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false; t.gameObject.SetActive(true);
                blue.Add(new Blue { burner = a.GetValue(0), flame = r, m = m, t = t, pipe = PipeR.GetValue(a.GetValue(0)) as Renderer, fan = fans.FirstOrDefault(x => x.name == "engine" + id) });
            }
        }

        // the glow inside the pipes is an orange picture: make a blue one from it, once
        static Texture2D Recolour(Texture from)
        {
            if (coldMap != null || from == null) return coldMap;
            var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32); var was = RenderTexture.active; Graphics.Blit(from, rt); RenderTexture.active = rt;
            var t = new Texture2D(256, 256, TextureFormat.RGBA32, true); t.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            var p = t.GetPixels(); for (int i = 0; i < p.Length; i++) { float l = Mathf.Max(p[i].r, Mathf.Max(p[i].g, p[i].b)); p[i] = new Color(l * .05f, l * .34f, l, 1f); }
            t.SetPixels(p); t.Apply(true, true); return coldMap = t;
        }

        float fire;      // 0 to 1 as the ramjets catch: a small blue flame straight away, which then grows with speed
        void Burn()
        {
            if (blue.Count == 0) return; float s = Mathf.SmoothStep(0f, 1f, ram); fire = Mathf.MoveTowards(fire, lit ? 1f : 0f, Time.deltaTime * 1.2f); float show = fire * Mathf.Lerp(.25f, 1f, ram); var c = plane.GetInputs(); float throttle = c != null ? c.throttle : 0f; bool test = Helper.Test.Value && GameManager.IsLocalAircraft(plane);
            float glow = Helper.BlueGlow.Value / Mathf.Max(.02f, Mathf.Pow(2f, See.Exposure())), swell = Mathf.InverseLerp(.4f, .05f, plane.airDensity);      // it spreads out in thin air
            foreach (var b in blue)
            {
                if (b.flame == null) continue;
                bool runs = plane.Ignition && b.fan != null && (bool)Works.GetValue(b.fan) && plane.GetFuelLevel() > 0f; float want = !runs ? 0f : test && throttle > .05f ? Mathf.Lerp(.4f, 1f, Mathf.InverseLerp(.1f, 1f, throttle)) : (float)Burning.GetValue(b.burner);
                b.amount = Mathf.MoveTowards(b.amount, want, Time.deltaTime * 3f); float level = b.amount * show; bool on = level > .01f; if (b.flame.enabled != on) b.flame.enabled = on;
                if (on) { b.m.SetVector(FlameId, new Vector4(Mathf.Clamp01(level), glow * (.94f + .12f * Mathf.PerlinNoise1D(Time.time * 22f + b.t.position.x)), Time.time % 600f, swell)); b.t.localScale = new Vector3(1f, 1f, Helper.RamLength.Value * Mathf.Lerp(.4f, 1f, level) * (1f + .05f * Mathf.PerlinNoise1D(Time.time * 15f))); }
                if (b.pipe == null) continue; if (b.pm == null) { b.pm = b.pipe.material; b.warm = b.pm.HasProperty(EmitMap) ? b.pm.GetTexture(EmitMap) : null; }
                bool cold = s > .5f; if (cold != b.cold && b.warm != null) { b.cold = cold; b.pm.SetTexture(EmitMap, cold ? Recolour(b.warm) : b.warm); }
                if (cold) b.pm.SetColor(Emit, Color.white * ((runs ? Mathf.Lerp(.05f, 1f, b.amount) : b.amount) * (2f * s - 1f) * 40f)); else if (s > 0f) b.pm.SetColor(Emit, b.pm.GetColor(Emit) * (1f - 2f * s));
            }
        }

        // The skin often loads after the game has set the cockpit loose from the aircraft, so the glass is looked up in the list made before that. Checked every second: a skin can change at any time in the hangar
        internal bool? Dark; Renderer[] panes; float paneAt;
        void Glass()
        {
            if (Dark == null || things == null || Time.unscaledTime < paneAt) return; paneAt = Time.unscaledTime + 1f;
            if (panes == null) panes = things.Where(t => t != null).Select(t => t.GetComponent<Renderer>()).Where(r => r != null && r.sharedMaterials.Any(m => m != null && (m.name.StartsWith("Wraith_glass") || m.name.StartsWith("Wraith_parts") && r.GetComponent<MeshFilter>()?.sharedMesh?.name.Contains("lod_cockpit") == true))).ToArray();
            try { int n = Helper.Tint(panes, Dark.Value); if (n > 0) Helper.Say.LogInfo("canopy glass: " + (Dark.Value ? "smoked" : "gold") + " on " + n + " pieces"); }
            catch (Exception e) { Dark = null; Helper.Say.LogWarning("canopy glass keeps its gold tint: " + e.Message); }
        }

        // On grass the wheels sink in, and the game's drag goes with the fourth power of the pressure under the tyre: a narrower contact patch bogs down much more
        static readonly FieldInfo Patch_ = AccessTools.Field(typeof(LandingGear), "contactArea"); readonly Dictionary<LandingGear, float> patch = new Dictionary<LandingGear, float>(); float softWas = 1f;
        void Tyres()
        {
            float soft = Mathf.Max(.05f, Helper.Fair(plane, Helper.Soft)); if (legs == null || Mathf.Approximately(soft, softWas)) return; softWas = soft;
            foreach (var l in legs) { if (l == null) continue; if (!patch.TryGetValue(l, out var a)) patch[l] = a = (float)Patch_.GetValue(l); Patch_.SetValue(l, a * Mathf.Pow(soft, -.25f)); }
        }

        // ---------------------------------------------------------------- lights go out five seconds after the wheels are up
        NavLights lights; Array lamps; MethodInfo toggle; float wheelsUp = -1f; bool dark;
        void Lights()
        {
            if (plane.gearState != LandingGear.GearState.LockedRetracted) { wheelsUp = -1f; dark = false; return; }
            if (wheelsUp < 0f) wheelsUp = Time.time; if (dark || Time.time < wheelsUp + 5f) return; dark = true;
            try
            {
                if (lamps == null) { lights = GetComponentInChildren<NavLights>(true); if (lights == null) return; lamps = (Array)AccessTools.Field(typeof(NavLights), "navLights").GetValue(lights); toggle = AccessTools.Method(AccessTools.Inner(typeof(NavLights), "NavLight"), "Toggle"); }
                foreach (var l in lamps) toggle.Invoke(l, new object[] { false });
            }
            catch (Exception e) { Helper.Say.LogWarning("lights: " + e.Message); }
        }

        // a flare starts wherever the plane was at its last physics step, which is up to a few metres from where it is drawn. Put it at its door for the first picture
        readonly List<KeyValuePair<Transform, Transform>> flares = new List<KeyValuePair<Transform, Transform>>();
        public void Flare(Transform flare, Transform door) => flares.Add(new KeyValuePair<Transform, Transform>(flare, door));

        // ---------------------------------------------------------------- moving parts
        class Mover { public Transform t; public Quaternion rest; public int order; public float amount; public bool inner; }
        readonly List<Mover> slats = new List<Mover>(), ramps = new List<Mover>(); readonly List<KeyValuePair<Transform, Turbofan>> spin = new List<KeyValuePair<Transform, Turbofan>>(); readonly List<KeyValuePair<Transform, Transform>> rams = new List<KeyValuePair<Transform, Transform>>();
        Mover pedalL, pedalR, lever; float gearUp = -1f;
        float ventClock, ventHold; bool ventsOpen;

        void Parts()
        {
            var all = new Dictionary<string, Transform>(); foreach (var t in things) if (t.name.StartsWith("Move_")) all[t.name] = t;
            foreach (var p in all)
            {
                if (p.Key.StartsWith("Move_Slat_")) slats.Add(new Mover { t = p.Value, rest = p.Value.localRotation, order = p.Key[p.Key.Length - 1] - '1' });
                else if (p.Key.StartsWith("Move_Ramp_")) ramps.Add(new Mover { t = p.Value, rest = p.Value.localRotation, inner = p.Key.EndsWith("1") });
            }
            Mover One(string n) => all.TryGetValue(n, out var t) ? new Mover { t = t, rest = t.localRotation } : null;
            pedalL = One("Move_Pedal_L"); pedalR = One("Move_Pedal_R"); lever = One("Move_GearLever");
            // engines are numbered from the left wing across: left outer, left inner, right inner, right outer
            var names = new[] { "Move_Fan_L2", "Move_Fan_L1", "Move_Fan_R1", "Move_Fan_R2" };
            for (int i = 0; i < 4; i++) { var f = fans.FirstOrDefault(x => x.name == "engine" + (i + 1)); if (f != null && all.TryGetValue(names[i], out var t)) spin.Add(new KeyValuePair<Transform, Turbofan>(t, f)); }
            foreach (var l in new[] { "L", "R" }) if (all.TryGetValue("Move_CanBody_" + l, out var b) && all.TryGetValue("Move_CanRod_" + l, out var q)) rams.Add(new KeyValuePair<Transform, Transform>(b, q));
        }

        void Animate()
        {
            if (plane.displayDetail < .1f) return;
            float dt = Time.deltaTime;
            // the ramps swing from the turbofan duct over to the ramjet duct
            foreach (var m in ramps) if (m.t != null) m.t.localRotation = m.rest * Quaternion.AngleAxis(-(m.inner ? 33.45f : 37.2f) * ram, Vector3.forward);
            // side vents spill the extra air while the engines change over, front one first, and flutter in the flow
            bool want = lit && ram < (ventsOpen ? .98f : .92f); if (want) ventHold = Time.time + .6f; bool open = Time.time < ventHold;      // shut for good just short of Mach 3, open again below about Mach 2.9: holding Mach 3 must not make them flap
            if (open != ventsOpen) { ventsOpen = open; ventClock = 0f; }
            ventClock += dt; float drift = 34.5f + 3.5f * Mathf.Sin(Time.time * 1.7f);
            foreach (var m in slats)
            {
                if (ventClock >= m.order * .08f) m.amount = Mathf.MoveTowards(m.amount, open ? 1f : 0f, dt / .4f);
                if (m.t != null) m.t.localRotation = m.rest * Quaternion.AngleAxis(Mathf.SmoothStep(0f, 1f, m.amount) * (drift + Mathf.Sin(Time.time * 9f + m.order * 1.1f) * .8f), Vector3.forward);
            }
            // cockpit: right pedal goes forward for right rudder, both for the brakes; the lever goes up as the wheels start to
            var c = plane.GetInputs();
            if (c != null) { float y = Mathf.Clamp(c.yaw, -1f, 1f) * 12f, b = Mathf.Clamp01(c.brake) * 6f; Turn(pedalL, y - b, 90f * dt); Turn(pedalR, -y - b, 90f * dt); }
            bool up = plane.gearState == LandingGear.GearState.LockedRetracted || plane.gearState == LandingGear.GearState.Retracting; Turn(lever, up ? 28f : -48f, gearUp < 0f ? 999f : 200f * dt); gearUp = 1f;
            foreach (var p in spin) if (p.Key != null && p.Value != null) p.Key.Rotate(0f, 0f, p.Value.GetRPM() * .45f * (1f - .8f * ram) * dt, Space.Self);
        }

        static void Turn(Mover m, float to, float step) { if (m == null || m.t == null) return; m.amount = Mathf.MoveTowards(m.amount, to, step); m.t.localRotation = m.rest * Quaternion.AngleAxis(m.amount, Vector3.forward); }

        // the canopy struts stay pointed at each other while it opens
        void LateUpdate()
        {
            if (flares.Count > 0) { foreach (var f in flares) if (f.Key != null && f.Value != null) f.Key.position = f.Value.position + f.Value.forward * .15f; flares.Clear(); }
            Burn();
            foreach (var p in rams)
            {
                if (p.Key == null || p.Value == null) continue; var d = p.Value.position - p.Key.position; if (d.sqrMagnitude < .01f || d.sqrMagnitude > 9f) continue;
                p.Key.rotation = Quaternion.LookRotation(d, transform.up); p.Value.rotation = Quaternion.LookRotation(-d, transform.up);
            }
        }

        // folded tips show up better on radar: 0.001 flat, 0.005 fully down. Added on top of whatever else changes it, such as open bays
        float shown;
        void Signature()
        {
            if (wings == null) wings = GetComponent<SwingWingController>(); if (wings == null) return;
            float want = Mathf.Clamp01(wings.GetWingAngle() / 40f) * .004f; if (Mathf.Abs(want - shown) < .00002f) return;
            plane.ModifyRCS(want - shown); shown = want;
        }

        // Tips down, the plane rides its own shockwave: more lift from under the wing, and less drag. Tips flat, it pays for it at high speed.
        // The lift is shared out so that the balance stays where it is with the tips down.
        class Share { public AeroPart part; public float lift, drag, liftNow, dragNow; }
        List<Share> shares; float riding, liftOn; bool told; static readonly FieldInfo DragArea = AccessTools.Field(typeof(AeroPart), "dragArea");
        void Shockwave(float mach)
        {
            if (wings == null || parts == null) return;
            if (shares == null)
            {
                shares = new List<Share>(); var root = GetComponent<AeroPart>();
                foreach (var u in parts) { var p = u as AeroPart; if (p == null) continue; float l = p == root ? 16f / 60f : p.name.StartsWith("wingroot_") ? 14f / 60f : p.name.StartsWith("wing1_") ? 8f / 60f : 0f; shares.Add(new Share { part = p, lift = l, drag = (float)DragArea.GetValue(p) }); }
            }
            float fold = Mathf.Clamp01(wings.GetWingAngle() / 40f), lift = fold * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 2.5f, mach)), fast = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 3.5f, mach)), drag = fast * Mathf.Lerp(Helper.Fair(plane, Helper.TipDrag), -Helper.Fair(plane, Helper.TipSave), fold);
            foreach (var x in shares)
            {
                if (x.part == null || x.part.IsDetached()) continue; float l = lift * Helper.Fair(plane, Helper.TipLift) * x.lift, d = drag * x.drag;
                if (Mathf.Abs(l - x.liftNow) > .001f) { x.part.ModifyWingArea(l - x.liftNow); x.liftNow = l; }
                if (Mathf.Abs(d - x.dragNow) > .0001f) { x.part.ModifyDrag(d - x.dragNow); x.dragNow = d; }
            }
            liftOn = lift; riding = fold * fast; if (!told && riding > .9f) { told = true; Tell("Tips down: riding the shockwave"); } else if (told && riding < .3f) told = false;
        }

        // the camera sees ground targets out to 30 km; with the laser in the slot the crew only have their eyes
        void Camera_()
        {
            if (eyes == null || plane.weaponManager == null) return;
            var sets = plane.weaponManager.hardpointSets; if (sets == null || sets.Length < 2) return;
            var hp = sets[1].hardpoints; if (hp == null || hp.Count() == 0) return; var m = hp.First().mount.WeaponMount; int now = m != null && m.jsonKey == "SB31_belly_camera" ? 1 : 0;
            if (now == cam) return; cam = now; SightRange.SetValue(eyes, now == 1 ? 30000f : eyeRange); Zoom.SetValue(eyes, now == 1 ? 4.8f : eyeZoom);
        }

        void Tell(string s)
        {
            if (!Helper.Message.Value || !GameManager.IsLocalAircraft(plane)) return;
            try { SceneSingleton<AircraftActionsReport>.i.ReportText(s, 3f); } catch (Exception e) { Helper.Say.LogDebug(e); }
        }
    }
}
