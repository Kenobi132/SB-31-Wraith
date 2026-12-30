using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace WraithHelper
{
    // Look down or back past the glass and the plane turns into a window: its own surfaces show the world behind them in white hot infrared.
    // The world camera leaves the plane out, the cockpit camera draws it as usual, and a last step paints the picture of the world over its surfaces.
    internal static class See
    {
        internal enum Style { WhiteHot, PlainColour }
        static ConfigEntry<bool> On, Always; static ConfigEntry<Style> Picture; static ConfigEntry<float> Bright, Gather_, Outline, Sky, Lines, Haze, Glare, Steep; static Light sun;

        // how much of the view the plane blocks, 0 to 9: rows from straight down to straight up, columns from behind over the left, front and right to behind, every 10 degrees. Worked out from the model, then made keener at the legs and behind, where it should always open up
        static readonly string[] Blocked = {
            "9999999999999999999999999999999999999",
            "9999999999999999999999999999999999999",
            "9999999999999999999999999999999999999",
            "9999999999999999999999999999999999999",
            "9999999999999999999999999999999999999",
            "9999999999999999999999999999999999999",
            "9999999999999987777777899999999999999",
            "9999999998887776333336777888999999999",
            "9999999997544455300035544457999999999",
            "8888888875111122332332211115788888888",
            "7777777750000001122211000000577777777",
            "7777777500000000000000000000057777777",
            "6666665000000000000000000000005666666",
            "5555500000000000000000000000000055555",
            "0000000000000000000000000000000000000",
            "0000000000000000000000000000000000000",
            "0000000000000000000000000000000000000",
            "0000000000000000000000000000000000000",
            "0000000000000000000000000000000000000"
        };
        // where the seven sensor windows look (right, up, forward) and the part each one sits in
        static readonly Vector3[] Look = { new Vector3(-.48f, -.26f, .84f), new Vector3(.48f, -.26f, .84f), new Vector3(-.96f, -.27f, 0f), new Vector3(.96f, -.27f, 0f), new Vector3(0f, -1f, 0f), new Vector3(-.49f, -.27f, -.83f), new Vector3(.49f, -.27f, -.83f) };
        static readonly string[] Seat = { "nose", "nose", "fuselage_F", "fuselage_F", "fuselage_FF", "engines_L", "engines_R" };

        static readonly int WorldId = Shader.PropertyToID("_WraithWorld"), HeatId = Shader.PropertyToID("_WraithHeat"), SizeId = Shader.PropertyToID("_WraithSize"), LookId = Shader.PropertyToID("_WraithLook"), ToneId = Shader.PropertyToID("_WraithTone"), EyesId = Shader.PropertyToID("_WraithEyes"), UpId = Shader.PropertyToID("_WraithUp"), HotId = Shader.PropertyToID("_WraithHot"), ShapeId = Shader.PropertyToID("_WraithShape"), LineId = Shader.PropertyToID("_WraithLine"), SunId = Shader.PropertyToID("_WraithSun"), BackId = Shader.PropertyToID("_WraithBack"), SeaId = Shader.PropertyToID("_WraithSea");
        static bool hooked, broken, wanted, hidden, told, skyKnown; static float fade, farWas = -1f, nextList, nextUnits; static int frame = -1;
        static Aircraft plane; static UnitPart[] parts; static Material paint; static RTHandle heat; static WorldStep worldStep; static PaintStep paintStep; static HeatStep heatStep; static ShapeStep shapeStep; static Camera cockpit;
        static readonly UnitPart[] seats = new UnitPart[7]; static readonly float[] full = new float[7]; static readonly Vector4[] eyes = new Vector4[7];

        struct Own { public Renderer r; public ShadowCastingMode mode; public bool off; }
        struct Draw { public Renderer r; public int sub; public float hot; }
        static readonly List<Own> own = new List<Own>(); static readonly List<Draw> skin = new List<Draw>(), warm = new List<Draw>();

        internal static void Settings(ConfigFile c)
        {
            On = c.Bind("See-through view", "Active", true, "Look down or back past the glass and the plane's own surfaces show the world behind them.");
            Picture = c.Bind("See-through view", "Picture", Style.WhiteHot, "White hot infrared, or the plain colours of the world.");
            Bright = c.Bind("See-through view", "Brightness", 1f, new ConfigDescription("Of the infrared picture.", new AcceptableValueRange<float>(.2f, 3f)));
            Gather_ = c.Bind("See-through view", "Light gathered", 1f, new ConfigDescription("Higher lifts dark ground, lower stops bright ground from washing out.", new AcceptableValueRange<float>(.1f, 8f)));
            Outline = c.Bind("See-through view", "Plane outline", .035f, new ConfigDescription("0 makes the plane vanish completely.", new AcceptableValueRange<float>(0f, 1f)));
            Sky = c.Bind("See-through view", "Sky brightness", 1f, new ConfigDescription("Of the sky seen through the seat and the canopy frame. Lower it if they show up brighter than the sky beside them, raise it if darker.", new AcceptableValueRange<float>(.3f, 1.5f)));
            Lines = c.Bind("See-through view", "Edge lines", .13f, new ConfigDescription("Brightness of the thin lines along the edges of the plane's own parts, all the way round. 0 for none.", new AcceptableValueRange<float>(0f, 1f)));
            Haze = c.Bind("See-through view", "Haze cut", 1f, new ConfigDescription("How strongly far, hazy ground is brought out.", new AcceptableValueRange<float>(0f, 3f)));
            Glare = c.Bind("See-through view", "Water glare cut", 1f, new ConfigDescription("How far the sun's reflection on water is held down. 0 leaves it as bright as it is.", new AcceptableValueRange<float>(0f, 1f)));
            Steep = c.Bind("See-through view", "Look-down angle", 40f, new ConfigDescription("Straight ahead, how many degrees down you must look before the plane turns see-through. The middle of the main screen is about 26 down, its lower edge about 35. Past the edges of the screen it quickly takes less.", new AcceptableValueRange<float>(15f, 70f)));
            Always = c.Bind("See-through view", "Always on", false, "For testing. Goes back off when the game restarts."); Always.Value = false;
        }

        // called for each Wraith as it appears; only the one you sit in is ever used
        internal static void Join(Aircraft a, Transform[] things)
        {
            try
            {
                if (broken) return; var holder = things.FirstOrDefault(t => t.name == "seeThrough"); var r = holder != null ? holder.GetComponent<Renderer>() : null;
                if (paint == null)
                {
                    var from = r != null ? r.sharedMaterial : null;
                    if (from == null || from.shader == null || !from.shader.isSupported || from.shader.name != "SB31/SeeThrough") { Break("its shader is not in the mod file"); return; }
                    paint = new Material(from) { name = "Wraith see-through" };
                }
                if (hooked) return; hooked = true; worldStep = new WorldStep(); paintStep = new PaintStep(); heatStep = new HeatStep(); shapeStep = new ShapeStep();
                RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End;
                Helper.Say.LogInfo("see-through view ready");
            }
            catch (Exception e) { Break(e.ToString()); }
        }

        static void Break(string why) { if (broken) return; broken = true; Helper.Say.LogWarning("see-through view switched off: " + why); try { Show(); Far(false); } catch { } fade = 0f; }

        static void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (broken) return;
            try
            {
                var m = SceneSingleton<CameraStateManager>.i; if (m == null || m.mainCamera == null) return;
                if (camera == m.mainCamera) { Step(m); if (fade <= 0f) return; skyKnown = false; Hide(); if (Picture.Value == Style.WhiteHot && Ready(camera)) { paint.SetMatrix(BackId, (GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix).inverse); paint.SetVector(SeaId, new Vector4(Datum.LocalSeaY, 0f, 0f, 0f)); Add(camera, heatStep); } }
                else if (camera == m.cockpitCamRender) { Show(); if (fade <= 0f || skin.Count == 0) return; 
                    // the edge of the world sinks below eye level with height, about 10 degrees at 21 km; measured from pictures of the game
                    float high = Mathf.Max(0f, camera.transform.position.y - Datum.originPosition.y); paint.SetVector(LineId, new Vector4(Lines.Value * Mathf.Lerp(1f, .3f, Mathf.InverseLerp(-.2f, .4f, Vector3.Dot(camera.transform.forward, plane.transform.forward))), -high / (95000f + 1.5f * high), skyKnown ? 1f : 0f, Haze.Value * Mathf.Lerp(.2f, 1f, high / 3000f)));
                    Add(camera, worldStep); Add(camera, shapeStep); Add(camera, paintStep);
                }
            }
            catch (Exception e) { Break(e.ToString()); }
        }

        static void End(ScriptableRenderContext context, Camera camera) { if (!hidden) return; var m = SceneSingleton<CameraStateManager>.i; if (m == null || camera == m.mainCamera) try { Show(); } catch (Exception e) { Break(e.ToString()); } }

        static void Add(Camera c, ScriptableRenderPass p) { var d = c.GetUniversalAdditionalCameraData(); if (d != null && d.scriptableRenderer != null) d.scriptableRenderer.EnqueuePass(p); }

        // once a picture: is the plane in the way, and what is there to draw
        static void Step(CameraStateManager m)
        {
            if (frame == Time.frameCount) return; frame = Time.frameCount;
            var a = m.followingUnit as Aircraft; bool mine = On.Value && a != null && !a.disabled && a.definition != null && a.definition.jsonKey == Helper.Key && m.currentState == m.cockpitState && m.cockpitCamRender != null && m.cockpitCamRender.enabled;
            if (!mine) { if (fade > 0f || farWas >= 0f) { fade = 0f; Far(false); } wanted = false; plane = null; return; }
            if (plane != a) Sit(a); cockpit = m.cockpitCamRender;
            var body = a.cockpit != null ? a.cockpit.transform : a.transform; var gaze = body.InverseTransformDirection(m.mainCamera.transform.forward); float block = Block(gaze);
            wanted = Always.Value || (wanted ? block > .32f && Below(gaze, 5f) : block > .52f && Below(gaze, 0f));
            fade = Mathf.MoveTowards(fade, wanted ? 1f : 0f, Time.unscaledDeltaTime / .3f); Far(fade > 0f); if (fade <= 0f) return;
            if (Time.unscaledTime > nextList) { nextList = Time.unscaledTime + 1f; Collect(); Sun(); }
            if (Picture.Value == Style.WhiteHot && Time.unscaledTime > nextUnits) { nextUnits = Time.unscaledTime + .2f; Warm(m.mainCamera); }
            for (int i = 0; i < 7; i++) { var p = seats[i]; float h = p == null || p.IsDetached() ? 0f : Mathf.InverseLerp(.3f, .75f, p.hitPoints / full[i]); var d = body.TransformDirection(Look[i].normalized); eyes[i] = new Vector4(d.x, d.y, d.z, h); }
            // brightness is given as it will look after the game's own exposure, light gathered follows the game's infrared targeting camera
            // no outline looking back: on flat faces like the seat it lights up the whole face, which then looks solid
            float dark = Mathf.InverseLerp(.4f, .02f, NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetAmbientLight() : .4f), shown = Mathf.Pow(2f, Exposure());
            paint.SetVectorArray(EyesId, eyes); paint.SetVector(UpId, new Vector4(body.up.x, body.up.y, body.up.z, Sky.Value)); paint.SetVector(LookId, new Vector4(Bright.Value * .85f / Mathf.Max(.02f, shown), Gather_.Value * Mathf.Pow(2f, Mathf.Lerp(-.5f, 3f, dark)), Mathf.SmoothStep(0f, 1f, fade), Outline.Value * Mathf.InverseLerp(-.15f, .35f, Vector3.Dot(m.mainCamera.transform.forward, body.forward)))); paint.SetVector(ToneId, new Vector4(Picture.Value == Style.WhiteHot ? 1f : 0f, .018f, Time.unscaledTime % 97f, 1f));
            if (heat == null) Shader.SetGlobalTexture(HeatId, Texture2D.blackTexture);
            if (!told && fade >= 1f) { told = true; Helper.Say.LogInfo($"see-through view on: {skin.Count} surfaces, {own.Count} hidden from the world camera, {warm.Count} warm things, exposure {Exposure():F2}, ambient {(1f - dark):F2}"); }
        }

        // where the sun stands, so its mirror image on water can be told from fire
        static void Sun()
        {
            if (sun == null || !sun.isActiveAndEnabled) { sun = RenderSettings.sun; if (sun == null || !sun.isActiveAndEnabled) sun = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional && l.isActiveAndEnabled).OrderByDescending(l => l.intensity).FirstOrDefault(); }
            var up = sun != null ? -sun.transform.forward : Vector3.down; paint.SetVector(SunId, new Vector4(up.x, up.y, up.z, Glare.Value * Mathf.InverseLerp(-.02f, .05f, up.y)));
        }

        // reading the screens must not switch it on: ahead, the look has to go below them; that eases off quickly past the edge of the screen, about 21 degrees out
        static bool Below(Vector3 v, float slack)
        {
            float side = Mathf.Abs(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg), down = -Mathf.Asin(Mathf.Clamp(v.normalized.y, -1f, 1f)) * Mathf.Rad2Deg; if (side > 50f) return true;
            return down > (side < 20f ? Steep.Value : side < 35f ? Mathf.Lerp(Steep.Value, 12f, (side - 20f) / 15f) : Mathf.Lerp(12f, 0f, (side - 35f) / 15f)) - slack;
        }

        static float Block(Vector3 v)
        {
            float az = (Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg + 180f) / 10f, el = (Mathf.Asin(Mathf.Clamp(v.normalized.y, -1f, 1f)) * Mathf.Rad2Deg + 90f) / 10f; int x = Mathf.Clamp((int)az, 0, 35), y = Mathf.Clamp((int)el, 0, 17);
            float At(int i, int j) => (Blocked[j][i] - '0') / 9f; return Mathf.Lerp(Mathf.Lerp(At(x, y), At(x + 1, y), az - x), Mathf.Lerp(At(x, y + 1), At(x + 1, y + 1), az - x), el - y);
        }

        static ColorAdjustments night; static NightVision goggles; static readonly System.Reflection.FieldInfo DayField = AccessTools.Field(typeof(ExposureController), "colorAdjustments"), NightVolume = AccessTools.Field(typeof(NightVision), "postProcessing"), NightField = AccessTools.Field(typeof(NightVision), "colorAdjustments");
        internal static float Exposure()
        {
            if (goggles == null) { goggles = UnityEngine.Object.FindFirstObjectByType<NightVision>(FindObjectsInactive.Include); }
            if (goggles != null) { var v = NightVolume.GetValue(goggles) as Volume; night = NightField.GetValue(goggles) as ColorAdjustments; if (v != null && v.enabled && night != null) return night.postExposure.value; }
            var day = DayField.GetValue(null) as ColorAdjustments; return day != null ? day.postExposure.value : 0f;
        }

        static void Far(bool on)
        {
            if (cockpit == null) { farWas = -1f; return; }
            if (on) { if (farWas < 0f) farWas = cockpit.farClipPlane; cockpit.farClipPlane = Mathf.Max(farWas, 60f); } else if (farWas >= 0f) { cockpit.farClipPlane = farWas; farWas = -1f; }
        }

        static void Sit(Aircraft a)
        {
            plane = a; nextList = 0f; nextUnits = 0f; own.Clear(); skin.Clear(); warm.Clear(); known.Clear(); parts = (a.partLookup ?? new List<UnitPart>()).Where(p => p != null).ToArray();
            for (int i = 0; i < 7; i++) { seats[i] = parts.FirstOrDefault(p => p.name == Seat[i]); full[i] = seats[i] != null ? Mathf.Max(1f, seats[i].hitPoints > 0f ? 100f : 1f) : 1f; }
        }

        static readonly List<MeshRenderer> found = new List<MeshRenderer>(); static readonly HashSet<Renderer> had = new HashSet<Renderer>(); static readonly List<Material> mats = new List<Material>();
        static void Collect()
        {
            Show(); own.Clear(); skin.Clear(); had.Clear(); int inside = cockpit.cullingMask; Take(plane.transform, inside); foreach (var p in parts) if (p != null && !p.IsDetached()) Take(p.transform, inside);
        }

        static void Take(Transform root, int inside)
        {
            root.GetComponentsInChildren(false, found);
            foreach (var r in found)
            {
                if (!r.enabled || !had.Add(r)) continue; var n = r.name; int layer = r.gameObject.layer; bool crew = layer == 3;
                if (n.StartsWith("LoD")) continue;
                if (n.Contains("flame") || n.Contains("Flame")) { own.Add(new Own { r = r, mode = ShadowCastingMode.Off, off = r.forceRenderingOff }); continue; }      // its own flames would hang in the view back as loose rings
                if (!crew) own.Add(new Own { r = r, mode = r.shadowCastingMode, off = r.forceRenderingOff });
                if ((inside >> layer & 1) == 0) continue; r.GetSharedMaterials(mats); bool pedal = n.StartsWith("Move_Pedal"), seat = n.StartsWith("EjectionSeat");
                for (int i = 0; i < mats.Count; i++)
                {
                    if (mats[i] == null) continue; var k = mats[i].name;
                    if (crew ? pedal || k.Contains("_see") : seat || k.StartsWith("Wraith_skin") || k.StartsWith("Wraith_parts") || k.StartsWith("jet_mechanical") || k.StartsWith("aircraft_structure")) skin.Add(new Draw { r = r, sub = i });
                }
            }
        }

        // the world camera leaves the plane out, but it keeps its shadow
        static void Hide() { if (hidden) return; hidden = true; foreach (var o in own) if (o.r != null) { if (o.mode == ShadowCastingMode.Off) o.r.forceRenderingOff = true; else o.r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; } }
        static void Show() { if (!hidden) return; hidden = false; foreach (var o in own) if (o.r != null) { if (o.mode == ShadowCastingMode.Off) o.r.forceRenderingOff = o.off; else o.r.shadowCastingMode = o.mode; } }

        // ---------------------------------------------------------------- what glows
        class Body { public Renderer[] r; public int[] subs; public float until; }
        static readonly Dictionary<Unit, Body> known = new Dictionary<Unit, Body>();
        static float Heat(Unit u) => u is Missile ? 1f : u is Aircraft a ? (a.Ignition ? 1f : .6f) : u is Ship ? .85f : u is Building ? .42f : .9f;
        static void Warm(Camera c)
        {
            warm.Clear(); var eye = c.transform.position; int budget = 12;
            foreach (var u in UnitRegistry.allUnits)
            {
                if (u == null || u == plane) continue; float far = (u.transform.position - eye).magnitude, reach = u is Building ? 12000f : 40000f; if (far > reach) continue;
                if (!known.TryGetValue(u, out var b) || Time.unscaledTime > b.until)
                {
                    if (budget-- <= 0) { if (b == null) continue; }
                    else { var l = new HashSet<Renderer>(u.GetComponentsInChildren<MeshRenderer>(true)); if (u.partLookup != null) foreach (var p in u.partLookup) if (p != null) l.UnionWith(p.GetComponentsInChildren<MeshRenderer>(true)); var a = l.Where(x => x != null && !x.name.Contains("lame")).ToArray(); b = known[u] = new Body { r = a, subs = a.Select(x => x.sharedMaterials.Length).ToArray(), until = Time.unscaledTime + 6f + far * .0003f }; }
                }
                float hot = Heat(u) * Mathf.Clamp01((reach - far) / (reach * .25f)); if (u is Building) { hot *= Mathf.InverseLerp(60f, 300f, far); if (hot < .02f) continue; }      // the hangar around you would glow as one white wall
                for (int k = 0; k < b.r.Length; k++) { if (warm.Count >= 700) return; var r = b.r[k]; if (r != null && r.enabled && r.isVisible && r.gameObject.activeInHierarchy) for (int i = 0; i < b.subs[k]; i++) warm.Add(new Draw { r = r, sub = i, hot = hot }); }
            }
        }

        static bool Ready(Camera c)
        {
            int w = Mathf.Max(1, c.pixelWidth), h = Mathf.Max(1, c.pixelHeight); var a = UniversalRenderPipeline.asset; if (a != null) { w = Mathf.Max(1, (int)(w * a.renderScale)); h = Mathf.Max(1, (int)(h * a.renderScale)); }
            if (heat != null && heat.rt != null && heat.rt.width == w && heat.rt.height == h) return true;
            heat?.Release(); heat = RTHandles.Alloc(w, h, GraphicsFormat.R8G8B8A8_UNorm, filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: "_WraithHeat"); Shader.SetGlobalTexture(HeatId, heat.rt); return true;
        }

        static Vector4 Size(ContextContainer f) { var d = f.Get<UniversalCameraData>().cameraTargetDescriptor; return new Vector4(d.width, d.height, 1f / d.width, 1f / d.height); }

        class Bag { public bool sky; public List<Draw> list; public Material m; public Vector4 size; }

        // 1: with the world camera, warm things into a picture of their own
        class HeatStep : ScriptableRenderPass
        {
            public HeatStep() { renderPassEvent = RenderPassEvent.AfterRenderingTransparents; ConfigureInput(ScriptableRenderPassInput.Depth); }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                try
                {
                    var res = frameData.Get<UniversalResourceData>(); var to = graph.ImportTexture(heat, new ImportResourceParams { clearOnFirstUse = true, clearColor = Color.clear, discardOnLastUse = false });
                    using (var b = graph.AddRasterRenderPass<Bag>("Wraith warm things", out var bag))
                    {
                        bag.sky = skyKnown = res.cameraDepthTexture.IsValid(); bag.list = bag.sky ? warm : none; bag.m = paint; bag.size = new Vector4(heat.rt.width, heat.rt.height, 1f / heat.rt.width, 1f / heat.rt.height);
                        b.SetRenderAttachment(to, 0, AccessFlags.Write); if (res.cameraDepthTexture.IsValid()) b.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
                        b.AllowPassCulling(false); b.AllowGlobalStateModification(true);
                        b.SetRenderFunc<Bag>((g, c) => { try { c.cmd.SetGlobalVector(SizeId, g.size); if (g.sky) c.cmd.DrawProcedural(Matrix4x4.identity, g.m, 2, MeshTopology.Triangles, 3); foreach (var x in g.list) if (x.r != null) { c.cmd.SetGlobalFloat(HotId, x.hot); c.cmd.DrawRenderer(x.r, g.m, x.sub, 1); } } catch (Exception e) { Break(e.ToString()); } });
                    }
                }
                catch (Exception e) { Break(e.ToString()); }
            }
        }
        static readonly List<Draw> none = new List<Draw>();

        // 2: before the cockpit is drawn, keep a copy of the finished world
        static TextureHandle world; static int worldFrame = -1;
        class WorldStep : ScriptableRenderPass
        {
            public WorldStep() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                worldFrame = -1;
                try
                {
                    var res = frameData.Get<UniversalResourceData>(); if (res.isActiveTargetBackBuffer) { Break("the game draws straight to the screen"); return; }
                    var d = graph.GetTextureDesc(res.activeColorTexture); d.name = "_WraithWorld"; d.msaaSamples = MSAASamples.None; d.bindTextureMS = false; d.clearBuffer = false; d.useMipMap = false; d.autoGenerateMips = false; d.filterMode = FilterMode.Bilinear; d.wrapMode = TextureWrapMode.Clamp;
                    world = graph.CreateTexture(d);
                    using (var b = graph.AddBlitPass(res.activeColorTexture, world, Vector2.one, Vector2.zero, passName: "Wraith copy of the world", returnBuilder: true)) { b.SetGlobalTextureAfterPass(world, WorldId); b.AllowPassCulling(false); }
                    worldFrame = Time.frameCount;
                }
                catch (Exception e) { Break(e.ToString()); }
            }
        }

        // 3: the plane's own surfaces once more, only as shapes, to find their edges
        static TextureHandle shape; static int shapeFrame = -1;
        class ShapeStep : ScriptableRenderPass
        {
            public ShapeStep() { renderPassEvent = RenderPassEvent.AfterRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                shapeFrame = -1; if (worldFrame != Time.frameCount) return;
                try
                {
                    var size = Size(frameData); int w = (int)size.x, h = (int)size.y;
                    shape = graph.CreateTexture(new TextureDesc(w, h) { format = GraphicsFormat.R16G16B16A16_SFloat, clearBuffer = true, clearColor = Color.clear, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "_WraithShape" });
                    var deep = graph.CreateTexture(new TextureDesc(w, h) { format = GraphicsFormat.D32_SFloat, clearBuffer = true, filterMode = FilterMode.Point, name = "_WraithShapeDepth" });
                    using (var b = graph.AddRasterRenderPass<Bag>("Wraith shape", out var bag))
                    {
                        bag.list = skin; bag.m = paint; b.SetRenderAttachment(shape, 0, AccessFlags.Write); b.SetRenderAttachmentDepth(deep, AccessFlags.Write); b.SetGlobalTextureAfterPass(shape, ShapeId); b.AllowPassCulling(false);
                        b.SetRenderFunc<Bag>((g, c) => { try { foreach (var x in g.list) if (x.r != null) c.cmd.DrawRenderer(x.r, g.m, x.sub, 3); } catch (Exception e) { Break(e.ToString()); } });
                    }
                    shapeFrame = Time.frameCount;
                }
                catch (Exception e) { Break(e.ToString()); }
            }
        }

        // 4: after the cockpit is drawn, paint that copy over the plane's own surfaces
        class PaintStep : ScriptableRenderPass
        {
            public PaintStep() { renderPassEvent = RenderPassEvent.AfterRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                if (worldFrame != Time.frameCount || shapeFrame != Time.frameCount) return;
                try
                {
                    var res = frameData.Get<UniversalResourceData>();
                    using (var b = graph.AddRasterRenderPass<Bag>("Wraith see-through", out var bag))
                    {
                        bag.list = skin; bag.m = paint; bag.size = Size(frameData);
                        b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.ReadWrite); b.UseTexture(world, AccessFlags.Read); if (shapeFrame == Time.frameCount) b.UseTexture(shape, AccessFlags.Read);
                        b.AllowPassCulling(false); b.AllowGlobalStateModification(true);
                        b.SetRenderFunc<Bag>((g, c) => { try { c.cmd.SetGlobalVector(SizeId, g.size); foreach (var x in g.list) if (x.r != null) c.cmd.DrawRenderer(x.r, g.m, x.sub, 0); } catch (Exception e) { Break(e.ToString()); } });
                    }
                }
                catch (Exception e) { Break(e.ToString()); }
            }
        }
    }
}
