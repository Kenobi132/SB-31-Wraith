// The SB-31's see-through view. Drawn over the plane's own surfaces, it shows the world behind them as a white hot infrared picture.
Shader "SB31/SeeThrough"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Transparent" }

        // the plane's own surfaces, seen from the cockpit
        Pass
        {
            Name "See"
            ZWrite Off ZTest LEqual Cull Off Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _WraithWorld, _WraithHeat, _WraithShape;
            float4 _WraithSize;      // width, height, 1/width, 1/height
            float4 _WraithLook;      // brightness of the picture, how much light it gathers, fade, outline
            float4 _WraithTone;      // 1 infrared or 0 plain colour, noise, time, heat glow
            float4 _WraithUp;        // the plane's own up, and how bright the sky is where it shows through a part
            float4 _WraithLine;      // brightness of the lines along the plane's edges, height of the horizon, 1 if it is known what is sky, how much haze is cut
            float4 _WraithSun;       // direction to the sun, how far its glare on water is held down
            float4 _WraithEyes[7];   // where each sensor window looks (world), and how healthy it is

            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o; o.pos = UnityObjectToClipPos(vertex); o.world = mul(unity_ObjectToWorld, vertex).xyz; o.normal = UnityObjectToWorldNormal(normal); return o;
            }
            float light(float3 c) { return dot(max(c, 0.0), float3(0.3, 0.59, 0.11)); }
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }

            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.pos.xy * _WraithSize.zw, px = _WraithSize.zw;
                float3 view = normalize(i.world - _WorldSpaceCameraPos);

                // each window covers about 50 degrees around it, and further upwards, so the seat and the canopy frame go too; where no healthy one looks, the plane stays solid
                float rise = max(0.0, dot(view, _WraithUp.xyz)); float3 aim = normalize(view - _WraithUp.xyz * rise * 0.8);
                float cover = 0, health = 0;
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float c = smoothstep(0.616, 0.725, dot(aim, _WraithEyes[k].xyz)) * step(0.01, _WraithEyes[k].w);
                    cover = max(cover, c); health = max(health, c * _WraithEyes[k].w);
                }

                float3 c0 = tex2Dlod(_WraithWorld, float4(uv, 0, 0)).rgb;
                float l0 = light(c0);
                float around = 0.25 * (light(tex2Dlod(_WraithWorld, float4(uv + px * float2(1.5, 0), 0, 0)).rgb) + light(tex2Dlod(_WraithWorld, float4(uv - px * float2(1.5, 0), 0, 0)).rgb)
                                     + light(tex2Dlod(_WraithWorld, float4(uv + px * float2(0, 1.5), 0, 0)).rgb) + light(tex2Dlod(_WraithWorld, float4(uv - px * float2(0, 1.5), 0, 0)).rgb));
                // far ground drowns in haze; a sensor sees through much of it, so the difference to the wider surroundings is drawn stronger
                float cut = _WraithLine.w * smoothstep(-0.75, -0.3, view.y), wide = 0, big = max(1.0, _WraithSize.y / 1080.0);
                [unroll] for (int w = 0; w < 12; w++) { float b = w * 0.5236; wide += min(light(tex2Dlod(_WraithWorld, float4(uv + px * big * float2(cos(b), sin(b)) * (w % 2 ? 70.0 : 30.0), 0, 0)).rgb), 2.5 * l0 + 0.02); }      // a glare nearby must not turn this spot black
                wide /= 12.0;
                float l = max(0.45 * l0, wide * (1 - 0.2 * cut) + (l0 - wide) * (1 + cut) + (l0 - around) * 0.8) * _WraithLook.y;

                float4 hs = tex2Dlod(_WraithHeat, float4(uv, 0, 0));      // warm things, sky, water
                // water throws the sun back like a mirror; to a heat sensor it is just cool water, so that patch may not outshine lit ground
                float3 mirrored = float3(view.x, abs(view.y), view.z);
                float glare = smoothstep(0.70, 0.93, dot(mirrored, _WraithSun.xyz)) * step(view.y, 0.0) * _WraithSun.w;
                float held = l * min(1.0, 1.2 / max(0.0001, wide * _WraithLook.y));      // on land: left alone, only a blinding patch is turned down as a whole, so its detail stays
                l = lerp(l, lerp(held, 0.13 * l / (l + 0.13), hs.b), glare);      // on water: cool

                // the ground is cool grey, the sky is cold, and anything far brighter than daylight is fire
                float t = 0.55 * (1 - exp(-1.7 * l));
                // with only sky behind a part it shows the real sky, so the part is simply gone. The horizon lies well below eye level when high up
                float sky = lerp(smoothstep(_WraithLine.y - 0.012, _WraithLine.y + 0.004, view.y), hs.g * smoothstep(_WraithLine.y - 0.03, _WraithLine.y - 0.015, view.y), _WraithLine.z);
                t = max(t, smoothstep(3.0, 7.0, l));

                float heat = hs.r, halo = 0; heat *= lerp(1.0, clamp(l0 / max(wide, 0.0001), 0.5, 1.4), step(heat, 0.45));      // walls keep their texture
                [unroll] for (int j = 0; j < 8; j++) { float a = j * 0.7854; halo += tex2Dlod(_WraithHeat, float4(uv + px * float2(cos(a), sin(a)) * (2.5 + 2.5 * (j % 2)), 0, 0)).r; }
                t = saturate(max(t, heat) + halo * 0.125 * 0.45 * (1 - heat) * _WraithTone.w);

                float grain = hash(i.pos.xy + frac(_WraithTone.z * 7.13) * 511.0) - 0.5;
                t = saturate(t + grain * _WraithTone.y * (1 + 5 * (1 - health)));

                float3 col = lerp(c0 * lerp(1.0, _WraithUp.w, sky), t * float3(0.95, 1.0, 0.96) * _WraithLook.x, _WraithTone.x * max(1 - sky, saturate(heat * 1.5 + halo * 0.05)));
                float rim = 1 - abs(dot(normalize(i.normal), view));
                col += rim * rim * rim * _WraithLook.w * _WraithLook.x * lerp(1.0, 0.35, sky);            // a faint outline of the plane itself

                // thin lines where its parts end or fold: on a flat face the nearness (1/distance) changes evenly across the picture, so any jump in that is an edge
                float2 one = px * round(big);
                float4 s0 = tex2Dlod(_WraithShape, float4(uv, 0, 0)), s1 = tex2Dlod(_WraithShape, float4(uv + float2(one.x, 0), 0, 0)), s2 = tex2Dlod(_WraithShape, float4(uv - float2(one.x, 0), 0, 0));
                float4 s3 = tex2Dlod(_WraithShape, float4(uv + float2(0, one.y), 0, 0)), s4 = tex2Dlod(_WraithShape, float4(uv - float2(0, one.y), 0, 0));
                float jump = (abs(s1.w + s2.w - 2 * s0.w) + abs(s3.w + s4.w - 2 * s0.w)) / max(s0.w, 0.0001);
                float fold = 1 - min(min(abs(dot(s0.xyz, s1.xyz)), abs(dot(s0.xyz, s2.xyz))), min(abs(dot(s0.xyz, s3.xyz)), abs(dot(s0.xyz, s4.xyz))));
                float edge = step(0.0001, s0.w) * max(smoothstep(0.015, 0.08, jump), 0.6 * smoothstep(0.04, 0.25, fold));
                col += edge * _WraithLine.x * _WraithLook.x * lerp(1.0, 0.6, sky);
                return float4(col, _WraithLook.z * cover);
            }
            ENDCG
        }

        // everything warm in the world, drawn into a picture of its own
        Pass
        {
            Name "Heat"
            ZWrite Off ZTest Always Cull Back
            Blend One One BlendOp Max
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D_float _CameraDepthTexture;
            float4 _WraithSize;
            float _WraithHot;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float deep : TEXCOORD2; };
            v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o; o.pos = UnityObjectToClipPos(vertex); o.world = mul(unity_ObjectToWorld, vertex).xyz; o.normal = UnityObjectToWorldNormal(normal); o.deep = o.pos.w; return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float scene = LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(i.pos.xy * _WraithSize.zw, 0, 0)).r);
                clip(scene + 0.5 + i.deep * 0.01 - i.deep);      // behind a hill or a building
                float facing = abs(dot(normalize(i.normal), normalize(i.world - _WorldSpaceCameraPos)));
                return float4(_WraithHot * (0.72 + 0.28 * facing), 0, 0, 0);
            }
            ENDCG
        }

        // marks where nothing but sky is, next to the warm things
        Pass
        {
            Name "Sky"
            ZWrite Off ZTest Always Cull Off
            Blend One One BlendOp Max
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D_float _CameraDepthTexture;
            float4 _WraithSize;
            float4x4 _WraithBack;      // from the picture back into the world
            float4 _WraithSea;         // height of the sea
            struct v2f { float4 pos : SV_POSITION; float2 clipped : TEXCOORD0; };
            v2f vert(uint id : SV_VertexID) { v2f o; o.pos = float4(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0, 0.5, 1.0); o.clipped = o.pos.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float raw = tex2Dlod(_CameraDepthTexture, float4(i.pos.xy * _WraithSize.zw, 0, 0)).r, far = step(0.9995, Linear01Depth(raw));
                float4 at = mul(_WraithBack, float4(i.clipped, raw, 1)); float water = 0;
                if (abs(at.w) > 1e-9) { float3 p = at.xyz / at.w; water = step(p.y, _WraithSea.x + 2.0 + 0.0005 * length(p - _WorldSpaceCameraPos)); }
                return float4(0, far, water * (1 - far), 0);
            }
            ENDCG
        }

        // the plane's own shape: which way each surface faces, and how near it is
        Pass
        {
            Name "Shape"
            ZWrite On ZTest LEqual Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float deep : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o; o.pos = UnityObjectToClipPos(vertex); o.normal = UnityObjectToWorldNormal(normal); o.deep = o.pos.w; return o;
            }
            float4 frag(v2f i) : SV_Target { return float4(normalize(i.normal), 1.0 / max(i.deep, 0.001)); }
            ENDCG
        }
    }
    Fallback Off
}
