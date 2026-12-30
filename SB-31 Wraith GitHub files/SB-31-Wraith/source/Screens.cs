// The Wraith's own pictures on the game's displays: damage picture, cockpit screen, start-up clip and wing tip gauge.
// The game's screens are left as they are; only the copies made for a Wraith are changed. The pictures are inside this file.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace WraithHelper
{
    public class Tips : MonoBehaviour { public Transform wing, input, wingR, inputR; public TMP_Text label; }

    // shows, hides and fades together with the picture beside it
    public class Alongside : MonoBehaviour
    {
        public RawImage lead, me; public CanvasGroup fade; public VideoPlayer clip; float waited; bool told;
        // the game sets the speed from the clip's length as the screen starts. If our clip has not loaded by then its length is still zero, and so is the speed: it would stand on its first, black picture
        void Run()
        {
            if (clip == null || Time.timeScale <= 0f) return; if (clip.playbackSpeed < .05f) clip.playbackSpeed = clip.length > .1 ? (float)clip.length / 5f : .8f;
            if (!clip.isPrepared || clip.isPlaying || clip.time > .05) waited = 0f; else if ((waited += Time.unscaledDeltaTime) > .3f) { waited = 0f; clip.Play(); }
            if (!told && clip.time > .2) { told = true; Helper.Say.LogInfo("start-up clip playing at " + clip.playbackSpeed.ToString("F2")); }
        }
        void LateUpdate()
        {
            bool on = lead != null && lead.isActiveAndEnabled; if (me.enabled != on) me.enabled = on; if (!on) return; Run();
            var c = lead.color; if (fade != null) c.a *= fade.alpha; if (me.color != c) me.color = c; if (me.texture != lead.texture) me.texture = lead.texture;
        }
    }

    static class Screens
    {
        const float Span = 42.4f, Nose = 1.2f;                      // the plan pictures are 42.4 m square with the nose 1.2 m from the top
        const float HingeY = 5.2f, HingeUp = .04f;                  // fold hinge from the middle of the gauge picture, metres
        static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();
        static bool Mine(Aircraft a) => a != null && a.definition != null && a.definition.jsonKey == Helper.Key;

        static byte[] Data(string file)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ui." + file)) { if (s == null) return null; var b = new byte[s.Length]; int n = 0; while (n < b.Length) { int r = s.Read(b, n, b.Length - n); if (r <= 0) break; n += r; } return b; }
        }

        static Sprite Pic(string name)
        {
            if (made.TryGetValue(name, out var s) && s != null) return s;
            var d = Data(name + ".png"); if (d == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Wraith_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontUnloadUnusedAsset };
            t.LoadImage(d); s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f); s.name = t.name; s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return made[name] = s;
        }

        static object Get(object o, string f) => AccessTools.Field(o.GetType(), f).GetValue(o);
        static void Put(object o, string f, object v) => AccessTools.Field(o.GetType(), f).SetValue(o, v);
        static Transform Named(Transform root, string n) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
        static void Try(string what, Action a) { try { a(); } catch (Exception e) { Helper.Say.LogWarning(what + " kept its stock look: " + e); } }
        static void Box(Transform t, float x, float y, float w, float h, float px = .5f, float py = .5f)
        {
            var r = (RectTransform)t; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.pivot = new Vector2(px, py); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, y); r.localRotation = Quaternion.identity; r.localScale = Vector3.one;
        }

        // ------------------------------------------------------------------ damage picture
        static Sprite Part(string n) => Pic("part_" + (n.StartsWith(Helper.Key) ? "FastBomber1" : n));      // the middle section is the aircraft's own root object
        public static void BeforeStatus(StatusDisplay __instance, Aircraft aircraft)
        {
            if (!Mine(aircraft)) return;
            Try("damage picture", () =>
            {
                var root = (RectTransform)__instance.transform; float size = root.sizeDelta.x, k = size / Span; var list = (IList)Get(__instance, "statusDisplays"); var kind = list.GetType().GetGenericArguments()[0];
                var old = new List<Image>(); foreach (var e in list) { var i = (Image)Get(e, "partImage"); if (i != null && !old.Contains(i)) old.Add(i); }
                var names = aircraft.partLookup.Where(p => p != null).Select(p => p.gameObject.name).Distinct().Where(n => Part(n) != null).ToList(); if (names.Count == 0) throw new Exception("no matching parts");
                float red = (float)Get(list[0], "redStatusThreshold"); list.Clear(); int at = 0;
                foreach (var n in names)
                {
                    var i = UnityEngine.Object.Instantiate(old[0].gameObject, root, false).GetComponent<Image>(); i.name = n; i.sprite = Part(n); Box(i.transform, 0, 0, size, size); i.transform.SetSiblingIndex(at++);
                    var e = Activator.CreateInstance(kind, true); Put(e, "partImage", i); Put(e, "redStatusThreshold", red); list.Add(e);
                }
                foreach (var i in old) UnityEngine.Object.Destroy(i.gameObject);
                ((Image)Get(__instance, "aircraftBackground")).sprite = Pic("status");
                // engine fire lamps over the four engines, their words where they were
                var lamps = new[] { 2.07f, .69f, -.69f, -2.07f };
                for (int n = 0; n < 4; n++)
                {
                    var t = root.Find("ENGINE " + (n + 1) + " FIRE") as RectTransform; if (t == null) continue; var was = t.anchoredPosition; t.anchoredPosition = new Vector2(-lamps[n] * k, size / 2 - (Nose + 33.8f) * k);
                    foreach (Transform c in t) ((RectTransform)c).anchoredPosition += was - t.anchoredPosition;
                }
            });
        }

        // ------------------------------------------------------------------ cockpit screen
        public static void AfterScreen(TacScreen __instance, Aircraft aircraft)
        {
            if (!Mine(aircraft)) return; var root = __instance.transform;
            Try("start-up clip", () =>
            {
                var boot = __instance.GetComponentInChildren<BootHandler>(true); var v = (VideoPlayer)Get(boot, "bootVideoPlayer"); var d = Data("boot.webm");
                var file = Path.Combine(BepInEx.Paths.CachePath, "SB31_Wraith_boot.webm"); if (!File.Exists(file) || new FileInfo(file).Length != d.Length) { Directory.CreateDirectory(BepInEx.Paths.CachePath); File.WriteAllBytes(file, d); }
                var stock = v.clip; v.errorReceived += (p, m) => { Helper.Say.LogWarning("start-up clip did not play: " + m); if (p.source != VideoSource.Url) return; p.source = VideoSource.VideoClip; p.clip = stock; p.Play(); };
                v.source = VideoSource.Url; v.url = file;
                Wide(boot, v);
            });
            // the game leaves the radar wedge on the scope lit even on aircraft without a radar
            Try("radar wedge", () => { if (aircraft.radar == null && Get(__instance, "radarCone") is Image cone) cone.enabled = false; });
            Try("weapon picture", () =>
            {
                var pic = Named(root, "frontProfile"); pic.GetComponent<Image>().sprite = Pic("weapons"); float size = ((RectTransform)pic).sizeDelta.x, k = size / Span;
                void At(string n, float x) { ((RectTransform)pic.Find(n)).anchoredPosition = new Vector2(1f, size / 2 - (Nose + x) * k); }
                // row and number follow the weapon slots, from the nose to the tail: the display colours row 1 by slot 1 and so on
                At("hardpoint", 3.6f); At("hardpoint (1)", 9.8f); At("hardpoint (2)", 16.7f); At("hardpoint (4)", 25.5f);
                foreach (var n in new[] { "hardpoint (3)", "hardpoint (5)" }) { var t = Named(root, n); if (t != null) t.gameObject.SetActive(false); }
                void Row(string n, string label) { var words = Named(root, n).GetComponentsInChildren<TMP_Text>(true); if (words.Length > 0) words[0].text = label; }
                Row("weaponStationPanel", "1 NOSE MODULE"); Row("weaponStationPanel (1)", "2 BELLY MODULE"); Row("weaponStationPanel (2)", "3 FORWARD BAY"); Row("weaponStationPanel (3)", "4 REAR BAY");
            });
            Try("engine dials", () =>
            {
                var gauge = AccessTools.Field(typeof(EngineTelemetry), "thrustGauge"); var top = AccessTools.Field(gauge.FieldType, "maxValue");
                foreach (var e in __instance.GetComponentsInChildren<EngineTelemetry>(true)) { var g = gauge.GetValue(e); top.SetValue(g, 120000f); gauge.SetValue(e, g); }
            });
        }

        // the display greys out every slot without ammunition of some kind, which would make the belly camera look like an empty slot
        public static void AfterPylons(PylonIndicator __instance)
        {
            if (!(Get(__instance, "attachedAircraft") is Aircraft a) || !Mine(a)) return;
            Try("belly camera on the weapon page", () =>
            {
                var sets = a.weaponManager.hardpointSets; if (sets.Length < 2 || sets[1].hardpoints.Count == 0) return; var h = sets[1].hardpoints[0]; var m = h.mount.WeaponMount; if (m == null || m.jsonKey != "SB31_belly_camera") return;
                var rows = (Array)Get(__instance, "pylonElementSets"); if (rows.Length < 2) return; var row = rows.GetValue(1); var theme = NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme; bool gone = h.part == null || h.part.IsDetached();
                AccessTools.Method(row.GetType(), "Update").Invoke(row, new object[] { gone ? theme.Alert : theme.AllClear, true });
            });
        }

        // the stock clip is only as wide as the title above it. Ours runs across the main display and on over the one beside it
        static void Wide(BootHandler boot, VideoPlayer v)
        {
            var screen = (RectTransform)boot.transform; var fit = screen.GetComponent<ContentSizeFitter>(); if (fit != null) fit.enabled = false; screen.sizeDelta = new Vector2(582f, screen.sizeDelta.y);
            var left = (RawImage)Get(boot, "bootVideoImage"); var ratio = left.GetComponent<AspectRatioFitter>(); if (ratio != null) ratio.enabled = false;
            const float cut = .7f, next = .711f; var r = (RectTransform)left.transform; r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(582f, 316f); left.uvRect = new Rect(0, 0, cut, 1);
            var g = new GameObject("BootVideoRight", typeof(RectTransform), typeof(CanvasRenderer)); g.layer = left.gameObject.layer; g.transform.SetParent(screen.parent, false); g.transform.SetAsLastSibling();
            var q = (RectTransform)g.transform; q.anchorMin = q.anchorMax = q.pivot = Vector2.zero; q.anchoredPosition = new Vector2(812f, 192f); q.sizeDelta = new Vector2(200f, 288f);
            var right = g.AddComponent<RawImage>(); right.texture = left.texture; right.material = left.material; right.color = left.color; right.raycastTarget = false; right.uvRect = new Rect(next, 0, 1f - next, 1); right.enabled = false;
            var f = g.AddComponent<Alongside>(); f.lead = left; f.clip = v; f.fade = left.GetComponent<CanvasGroup>(); f.me = right;
        }

        // ------------------------------------------------------------------ hangar
        // the menu calls anything without a warhead a gun, so the camera's details are written here
        public static void AfterInfo(AircraftSelectionMenu __instance, WeaponMount mount)
        {
            if (mount == null) return; bool camera = mount.jsonKey == "SB31_belly_camera"; if (!camera && mount.jsonKey != "SB31_nose_jammer") return;
            void Say(string f, string t) { if (Get(__instance, f) is TMP_Text x) x.text = t; }
            Say("weaponSeeker", camera ? "Camera" : "Jammer"); Say("weaponRange", "R: " + UnitConverter.DistanceReading(camera ? 30000f : 75000f)); Say("weaponAP", "-"); Say("weaponHE", "-"); Say("weaponRCS", "-"); Say("weaponCost", "-");
        }

        // ------------------------------------------------------------------ flares
        // see Systems.Flare
        public static void AfterFlare(IRFlare __instance, Aircraft aircraft, Transform launchPoint) { if (!Mine(aircraft)) return; var y = aircraft.GetComponent<Systems>(); if (y != null) y.Flare(__instance.transform, launchPoint); }

        // ------------------------------------------------------------------ wing tip gauge on the flat display
        public static void BeforeGauge(WingAngleGauge __instance, Aircraft aircraft)
        {
            if (!Mine(aircraft) || __instance.GetComponent<Tips>() != null) return;
            Try("wing tip gauge", () =>
            {
                const float U = 7.1f; var scaler = __instance.transform.Find("scaler"); var body = scaler.Find("fuselage"); var arc = scaler.Find("tiltArc"); var side = scaler.Find("pivotOffset"); var input = side.Find("inputPivot"); var wing = side.Find("wingPivot"); var mark = input.Find("inputMarker"); var tip = wing.Find("wingIcon");
                void Set(Transform t, string s) { var i = t.GetComponent<Image>(); i.sprite = Pic(s); i.preserveAspect = false; }
                Set(body, "tips_body"); Set(arc, "tips_arc"); Set(mark, "tips_marker"); Set(tip, "tips_wing");
                Box(body, 0, 0, 18 * U, 9 * U); Box(arc, -HingeY * U, HingeUp * U, 8 * U, 8 * U); Box(side, -HingeY * U, HingeUp * U, 0, 0); Box(input, 0, 0, 0, 0); Box(wing, 0, 0, 0, 0);
                Box(mark, -3.72f * U, 0, .55f * U, .55f * U); Box(tip, 0, 0, 4.5f * U, 1.125f * U, 1f - .4f / 4.5f, .5f);
                var twin = new GameObject("rightSide", typeof(RectTransform)).transform; twin.gameObject.layer = scaler.gameObject.layer; twin.SetParent(scaler, false); Box(twin, 0, 0, 0, 0); twin.localScale = new Vector3(-1, 1, 1);
                var arc2 = UnityEngine.Object.Instantiate(arc.gameObject, twin, false).transform; var side2 = UnityEngine.Object.Instantiate(side.gameObject, twin, false).transform; var input2 = side2.Find("inputPivot"); var wing2 = side2.Find("wingPivot");
                Put(__instance, "fadeImages", new[] { body, arc, mark, tip, arc2, input2.Find("inputMarker"), wing2.Find("wingIcon") }.Select(t => t.GetComponent<Image>()).ToArray());
                var c = __instance.gameObject.AddComponent<Tips>(); c.wing = wing; c.input = input; c.wingR = wing2; c.inputR = input2; c.label = (TMP_Text)Get(__instance, "label");
            });
        }

        public static void AfterRefresh(WingAngleGauge __instance)
        {
            var c = __instance.GetComponent<Tips>(); if (c == null) return; c.wingR.localRotation = c.wing.localRotation; c.inputR.localRotation = c.input.localRotation;
            if (c.label != null && c.label.enabled) { var s = c.label.text; if (s.StartsWith("WING")) c.label.text = "TIPS" + s.Substring(4); }
        }

        // ------------------------------------------------------------------ and on the 3D one
        public static void Before3D(MonoBehaviour __instance, Aircraft aircraft)
        {
            if (!Mine(aircraft) || __instance.GetComponent<Tips>() != null) return;
            Try("3D wing tip gauge", () =>
            {
                const float U = 1.13f; var root = __instance.transform; var body = root.Find("FuselageIcon"); var arc = root.Find("InputCircle"); var input = root.Find("InputAnchor"); var wing = root.Find("WingAnchor"); var mark = input.Find("InputMarker"); var tip = wing.Find("WingIcon"); var label = root.Find("Label");
                var paint = tip.GetComponent<MeshRenderer>().sharedMaterial;
                void Set(Transform t, string s, float x, float y, float w, float h) { var m = new Material(paint) { name = "Wraith_" + s }; m.SetTexture("_BaseMap", Pic(s).texture); t.GetComponent<MeshRenderer>().sharedMaterial = m; t.localPosition = new Vector3(x * U, y * U, 0); t.localRotation = Quaternion.identity; t.localScale = new Vector3(w * U, h * U, 1); }
                Set(body, "tips_body", 0, 0, 18, 9); Set(arc, "tips_arc", -HingeY, HingeUp, 8, 8); Set(mark, "tips_marker", -3.72f, 0, .55f, .55f); Set(tip, "tips_wing", -1.85f, 0, 4.5f, 1.125f);
                input.localPosition = wing.localPosition = new Vector3(-HingeY * U, HingeUp * U, 0); if (label != null) ((RectTransform)label).anchoredPosition = new Vector2(2.2f, 4.6f);
                var twin = new GameObject("RightSide").transform; twin.gameObject.layer = root.gameObject.layer; twin.SetParent(root, false); twin.localScale = new Vector3(-1, 1, 1);
                Transform Copy(Transform t) { var n = UnityEngine.Object.Instantiate(t.gameObject, twin, false); n.name = t.name; return n.transform; }
                var arc2 = Copy(arc); var input2 = Copy(input); var wing2 = Copy(wing); var all = ((MeshRenderer[])Get(__instance, "fadeRenderers")).ToList();
                all.AddRange(new[] { arc2, input2.Find("InputMarker"), wing2.Find("WingIcon") }.Select(t => t.GetComponent<MeshRenderer>())); Put(__instance, "fadeRenderers", all.ToArray());
                var c = __instance.gameObject.AddComponent<Tips>(); c.wing = wing; c.input = input; c.wingR = wing2; c.inputR = input2; c.label = (TMP_Text)Get(__instance, "label");
            });
        }

        static readonly Dictionary<Type, FieldInfo> shown = new Dictionary<Type, FieldInfo>();
        static int Shown(object o) { var t = o.GetType(); if (!shown.TryGetValue(t, out var f)) shown[t] = f = AccessTools.Field(t, "lastDisplayedAngle"); return (int)f.GetValue(o); }
        public static void Before3DRefresh(MonoBehaviour __instance, out int __state) { __state = Shown(__instance); }
        public static void After3DRefresh(MonoBehaviour __instance, int __state)
        {
            var c = __instance.GetComponent<Tips>(); if (c == null) return; c.wingR.localRotation = c.wing.localRotation; c.inputR.localRotation = c.input.localRotation;
            int now = Shown(__instance); if (now != __state && c.label != null) c.label.SetText("TIPS {0}°", now);
        }
    }
}
