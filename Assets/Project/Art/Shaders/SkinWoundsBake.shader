// Paints injuries onto the survivor's skin texture, in the texture's own space (the body mesh is drawn flattened
// out by its UVs), with every wound placed on the posed body in 3D so it crosses UV seams cleanly.
//  Pass 0 multiplies the colour into a copy of the skin texture: cuts and scabs, red swollen edges, raw grazes,
//         bruises and dirt.
//         Fresh cuts bleed: blood smeared round them and trickles running off along the limb, ending in a drop.
//  Pass 1 writes a mask for the skin shader: R = cut / scab, G = raw graze and swelling, B = dirt, A = blood.
// Used only at runtime by SkinWounds.cs.
Shader "Hidden/SilentSignal/Skin Wounds Bake"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"

        #define MAX_SCRATCH 48
        float4 _ScratchA[MAX_SCRATCH]; // xyz start, w length
        float4 _ScratchB[MAX_SCRATCH]; // xyz direction, w width
        float4 _ScratchC[MAX_SCRATCH]; // xyz across the skin (surface tangent), w depth (0 graze .. 1 cut)
        float4 _ScratchD[MAX_SCRATCH]; // x parallel lines, y seed
        float4 _ScratchE[MAX_SCRATCH]; // xyz direction blood runs (in the skin), w freshness (0 dry scab .. 1 bleeding)
        int _ScratchCount;
        float4 _Grime[24];             // xyz centre, w radius
        int _GrimeCount;
        float4 _Bruise[12];            // xyz centre, w radius
        int _BruiseCount;

        struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
        struct v2f { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };

        v2f vert(appdata v)
        {
            v2f o;
            float2 c = v.uv * 2.0 - 1.0;
            #if UNITY_UV_STARTS_AT_TOP
                c.y = -c.y;
            #endif
            o.pos = float4(c, 0.5, 1.0);
            o.p = v.vertex.xyz;
            return o;
        }

        float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        struct Wounds { float cut; float halo; float raw; float depth; float grime; float bruise; float blood; float fresh; };

        // Blood that ran from a cut: a few thin rivulets along the run direction, thinning out, each ending in a drop.
        float Trickles(float3 p, int k)
        {
            float3 a = _ScratchA[k].xyz, d = _ScratchB[k].xyz, side = _ScratchC[k].xyz, run = _ScratchE[k].xyz;
            float len = _ScratchA[k].w, wd = _ScratchB[k].w, fresh = _ScratchE[k].w, seed = _ScratchD[k].y;
            if (fresh < 0.15 || dot(run, run) < 0.5) return 0;
            float3 nrm = normalize(cross(d, side));
            float3 lat = normalize(cross(nrm, run));
            float best = 0;
            for (int j = 0; j < 3; j++)
            {
                float h = hash(float3(seed, j, 11));
                float3 o = a + d * len * lerp(0.2, 0.8, hash(float3(seed, j, 5)));
                float tl = fresh * lerp(0.012, 0.045, h);
                float3 q = p - o;
                if (abs(dot(q, nrm)) > 0.015) continue;
                float s = dot(q, run);
                if (s < 0 || s > tl + wd * 4) continue;
                float u = s / tl;
                float x = dot(q, lat) + (noise(float3(s * 90.0, seed + j, 2)) - 0.5) * wd * 2.5;
                float wdt = wd * lerp(1.3, 0.55, saturate(u));
                float rill = smoothstep(wdt, wdt * 0.35, abs(x)) * step(s, tl);
                float drop = smoothstep(wd * 1.9, wd * 0.8, length(float2(x, s - tl)));
                best = max(best, max(rill, drop) * lerp(0.6, 1.0, h));
            }
            return best;
        }

        Wounds Evaluate(float3 p)
        {
            Wounds w = (Wounds)0;
            // Noise is taken near the body, not at its world position: large coordinates times a high frequency run out
            // of float precision and the noise breaks into blocks.
            float3 np = p - _ScratchA[0].xyz;
            for (int k = 0; k < _ScratchCount; k++)
            {
                float3 a = _ScratchA[k].xyz, d = _ScratchB[k].xyz, side = _ScratchC[k].xyz;
                float len = _ScratchA[k].w, wd = _ScratchB[k].w, depth = _ScratchC[k].w;
                int lines = (int)_ScratchD[k].x;
                float seed = _ScratchD[k].y;
                float3 rel = p - a;
                float along = dot(rel, d);
                float fresh = _ScratchE[k].w;
                w.blood = max(w.blood, Trickles(p, k));
                if (along < -wd * 14 || along > len + wd * 14) continue;
                // Only the skin facing the wound, never the far side of the limb.
                if (abs(dot(rel, cross(d, side))) > 0.012) continue;
                float across = dot(rel, side);
                float u = saturate(along / len);
                float taper = sin(u * 3.14159);
                float wob = (noise(float3(along * 60.0, seed, 0)) - 0.5) * wd * 1.6
                          + (u - 0.5) * (u - 0.5) * wd * 4.0 * (noise(float3(seed, 7, 1)) - 0.5);
                float core = 0, halo = 0, near = 1e5;
                for (int l = 0; l < lines; l++)
                {
                    float off = (l - (lines - 1) * 0.5) * wd * 3.4;
                    float dd = abs(across - off - wob * (1.0 + l * 0.3));
                    near = min(near, dd);
                    // Scabbed cuts break up along their length.
                    float dash = smoothstep(0.22, 0.45, noise(float3(along * (35.0 + l * 9.0), seed + l, 3.0)));
                    float wl = wd * taper * (0.55 + 0.45 * dash);
                    // (Edges in rising order: at the tapered ends a reversed pair would flip and fill the whole area.)
                    core = max(core, (1.0 - smoothstep(wl * 0.3, wl + 1e-6, dd)) * (0.45 + 0.55 * dash) * step(1e-3, taper));
                    halo = max(halo, (1.0 - smoothstep(wd * 0.6, wd * (0.6 + 7.0 * taper) + 1e-5, dd)) * taper);
                }
                // A graze (shallow, several lines) scrapes the skin raw between and around its lines.
                float span = (lines - 1) * wd * 1.7 + wd * 2.0;
                float raw = (1.0 - saturate(depth * 2.0)) * smoothstep(span + wd * 2.5, span * 0.4, abs(across - wob))
                          * taper * (0.45 + 0.55 * noise(np * 900.0 + seed));
                // Blood smeared round the wound: patchy, mostly round deep fresh cuts, pin-pricks of it in grazes.
                float reach = wd * lerp(4.0, 13.0, saturate(taper + 0.25)) * lerp(0.6, 1.2, fresh);
                float smear = smoothstep(reach, wd * 1.5, near) * smoothstep(0.35, 0.7, noise(np * 230.0 + seed * 3.1) * 0.6 + noise(np.zxy * 640.0 + seed) * 0.4)
                            * saturate(depth * 1.4) * lerp(0.35, 1.0, fresh);
                float specks = raw * smoothstep(0.6, 0.78, noise(np * 1500.0 + seed));
                w.blood = max(w.blood, max(smear * 0.8, specks));
                if (core * depth > w.cut * w.depth) { w.depth = depth; w.fresh = fresh; }
                w.cut = max(w.cut, core);
                w.halo = max(w.halo, halo);
                w.raw = max(w.raw, raw);
            }
            for (int g = 0; g < _GrimeCount; g++)
            {
                float nr = saturate(1.0 - length(p - _Grime[g].xyz) / _Grime[g].w);
                w.grime = max(w.grime, nr * nr);
            }
            float patch = smoothstep(0.35, 0.75, noise(np * 55.0)) * 0.7 + noise(np * 210.0) * 0.3;
            w.grime = saturate(w.grime * patch * 1.4);
            for (int b = 0; b < _BruiseCount; b++)
            {
                float nr = saturate(1.0 - length(p - _Bruise[b].xyz) / _Bruise[b].w);
                w.bruise = max(w.bruise, smoothstep(0.0, 0.8, nr) * (0.6 + 0.4 * noise(np * 80.0 + b)));
            }
            return w;
        }
        ENDCG

        // 0: colour (multiplied into the skin copy)
        Pass
        {
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 frag(v2f i) : SV_Target
            {
                Wounds w = Evaluate(i.p);
                float3 m = 1;
                // Bruise: blue-purple under the skin, yellowing at the edge.
                m *= lerp(1, lerp(float3(0.93, 0.86, 0.66), float3(0.62, 0.48, 0.62), saturate(w.bruise * 1.6)), saturate(w.bruise * 1.3) * 0.8);
                // Swollen, reddened skin round every wound.
                m *= lerp(1, float3(1.0, 0.70, 0.64), w.halo * 0.75);
                // Raw graze: weeping pink-red, flecked darker.
                m *= lerp(1, float3(0.82, 0.42, 0.36), w.raw * 0.85);
                // Blood round the wounds: dark, drying to brown at the thin edges.
                float3 bloodTint = lerp(float3(0.46, 0.16, 0.12), float3(0.30, 0.035, 0.03), saturate(w.blood * 1.4));
                m *= lerp(1, bloodTint, saturate(w.blood) * 0.92);
                // Cut: dark red to a drying brown-black scab in the middle; a fresh gash stays open, wet and red inside.
                float3 cutTint = lerp(float3(0.70, 0.30, 0.26), float3(0.30, 0.05, 0.04), w.depth);
                float3 inside = lerp(float3(0.16, 0.04, 0.03), float3(0.42, 0.05, 0.045), w.fresh);
                cutTint = lerp(cutTint, inside, smoothstep(0.7, 1.0, w.cut) * w.depth);
                m *= lerp(1, cutTint, saturate(w.cut * 1.15));
                // Sand and grime.
                m *= lerp(1, float3(0.70, 0.62, 0.52), w.grime);
                return m;
            }
            ENDCG
        }

        // 1: mask for the skin shader
        Pass
        {
            Blend One Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target
            {
                Wounds w = Evaluate(i.p);
                return float4(saturate(w.cut * (0.4 + 0.6 * w.depth)), saturate(max(w.raw, w.halo * 0.5)), w.grime,
                              saturate(max(w.blood, w.cut * w.fresh)));
            }
            ENDCG
        }
    }
}
