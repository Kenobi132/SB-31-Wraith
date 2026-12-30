// The SB-31's ramjet flame. The mesh is only a hull: for every pixel this walks through the flame behind it and adds up the glow,
// so it looks full from the side, from behind and from any angle between. Metres, out of the nozzle along -Z.
Shader "SB31/RamFlame"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Name "Flame"
            ZWrite Off ZTest LEqual Cull Back
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _WraithFlame;     // strength 0 to 1, brightness, time, how much it swells in thin air 0 to 1

            struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.at = vertex.xyz; return o; }

            float hash(float3 p) { p = frac(p * 0.3183 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            // glow per metre at a point: x the wide plume, y the bright heart, z the shock diamonds
            float3 glow(float3 p)
            {
                float z = -p.z, s = saturate(z / 13.0), r = length(p.xy);
                float swell = 1 + 0.35 * _WraithFlame.w * smoothstep(0.0, 1.6, z);
                float R = (0.43 + 0.13 * smoothstep(0.0, 1.5, z) - 0.30 * s) * swell;
                float start = smoothstep(0.0, 0.12, z), end = (1 - s) * (1 - s);

                float lick = noise(float3(p.xy * 3.2, z * 1.1 + _WraithFlame.z * 26.0));
                float q = r / R, plume = exp(-q * q * q * 2.6) * lerp(1.0, 0.45 + 1.1 * lick, saturate(0.25 + s * 1.6));
                float h = r / (0.20 * swell), heart = exp(-h * h) * exp(-z * 0.26);

                float cell = (z - 0.30) / 1.22, k = floor(cell), f = abs(frac(cell) - 0.5) * 2;
                float fade = pow(0.80, max(0.0, k)) * step(0.0, cell) * step(k, 6.5);
                float rk = 0.40 * pow(0.93, max(0.0, k)), body = saturate(1 - f / 1.05 - r / rk);
                float diamond = body * body * (3 - 2 * body) * fade;
                plume *= 1 + 0.55 * (1 - f) * fade;                                // the plume itself brightens around each one
                return float3(plume * start * end, heart * start * end, diamond);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, d = normalize(i.at - eye);
                float metres = length(mul((float3x3)unity_ObjectToWorld, d));

                // from the hull to where the ray leaves it: the far wall or either end
                float a = max(dot(d.xy, d.xy), 1e-5), b = dot(i.at.xy, d.xy), c = dot(i.at.xy, i.at.xy) - 0.7225;
                float far = (-b + sqrt(max(0.0, b * b - a * c))) / a;
                far = min(far, d.z > 0 ? -i.at.z / max(d.z, 1e-5) : (-13.0 - i.at.z) / min(d.z, -1e-5));
                far = clamp(far, 0.0, 14.0);

                float jitter = frac(52.9829 * frac(dot(i.pos.xy, float2(0.06711, 0.00584)))), stride = far / 36.0;
                float3 sum = 0;
                [loop] for (int n = 0; n < 36; n++) sum += glow(i.at + d * (stride * (n + jitter)));
                sum *= stride * metres;

                // each part tops out by itself, so looking straight up the pipe is bright but still blue
                float3 full = 1 - exp(-sum * float3(1.75, 2.2, 3.6));
                float power = _WraithFlame.x;
                float3 col = full.x * float3(0.030, 0.200, 1.00) * 1.15 + full.y * float3(0.10, 0.48, 1.30) + full.z * power * float3(0.30, 0.78, 1.45);
                float cover = saturate(full.x * 0.80 + full.y * 0.25 + full.z * 0.30) * power;
                return float4(col * power * _WraithFlame.y, cover);
            }
            ENDCG
        }
    }
    Fallback Off
}
