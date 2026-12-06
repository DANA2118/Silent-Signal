// Shared by the island sky and the ocean, so the water reflects exactly the sky the player sees.
// All values are set as globals by IslandSky.cs every frame.
#ifndef SILENT_SIGNAL_ISLAND_SKY_COMMON
#define SILENT_SIGNAL_ISLAND_SKY_COMMON

float3 _SS_SunDir;          // direction towards the sun
float3 _SS_SunColor;        // HDR
float3 _SS_SkyZenith;
float3 _SS_SkyHorizon;      // horizon away from the sun
float3 _SS_SkyHorizonSun;   // horizon under the sun (dawn glow)
float3 _SS_HazeColor;       // matches the fog colour so the sea fades into the sky
float4 _SS_SkyParams;       // x haze amount, y haze falloff, z sun disk intensity, w sun glow
float4 _SS_CloudParams;     // x cover 0-1, y softness, z scale, w opacity
float4 _SS_CloudWind;       // xy wind (uv per second), z time
float3 _SS_CloudLight;
float3 _SS_CloudShadow;

float SS_Hash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float SS_ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = SS_Hash12(i);
    float b = SS_Hash12(i + float2(1, 0));
    float c = SS_Hash12(i + float2(0, 1));
    float d = SS_Hash12(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float SS_Fbm(float2 p, int octaves)
{
    float sum = 0.0, amp = 0.5;
    const float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);
    [unroll(6)] for (int i = 0; i < octaves; i++)
    {
        sum += amp * SS_ValueNoise(p);
        p = mul(rot, p) * 2.03 + 17.1;
        amp *= 0.5;
    }
    return sum;
}

// Cloud density 0-1 along a view direction (0 below the horizon).
float SS_CloudDensity(float3 dir, int octaves, out float lightAmount)
{
    lightAmount = 1.0;
    if (dir.y <= 0.0) return 0.0;
    float2 uv = dir.xz / (dir.y + 0.12) * _SS_CloudParams.z + _SS_CloudWind.xy * _SS_CloudWind.z;
    float n = SS_Fbm(uv, octaves);
    float cover = _SS_CloudParams.x;
    float density = saturate((n - (1.0 - cover)) / max(_SS_CloudParams.y, 0.01));
    // Cheap self-shadowing: denser towards the sun means a darker underside.
    float towardsSun = SS_Fbm(uv + _SS_SunDir.xz * 0.12, max(octaves - 2, 2));
    lightAmount = saturate(1.0 - (towardsSun - n) * 4.0 - density * 0.35);
    return density * smoothstep(0.0, 0.16, dir.y) * _SS_CloudParams.w;
}

// Sky radiance in a direction. clouds: 0 = none, otherwise number of noise octaves.
float3 SS_SkyColor(float3 dir, int cloudOctaves)
{
    dir = normalize(dir);
    float3 sunDir = normalize(_SS_SunDir);
    float h = dir.y;
    float hUp = saturate(h);

    // Horizon is warm under the sun and cool on the opposite side.
    float2 flatDir = normalize(dir.xz + 1e-5);
    float2 flatSun = normalize(sunDir.xz + 1e-5);
    float sunSide = saturate(dot(flatDir, flatSun) * 0.5 + 0.5);
    float3 horizon = lerp(_SS_SkyHorizon, _SS_SkyHorizonSun, pow(sunSide, 3.0));
    float g = pow(smoothstep(0.0, 0.75, hUp), 0.6);
    float3 sky = lerp(horizon, _SS_SkyZenith, g);
    // Orange mixed straight into blue turns magenta: pass through a pale, desaturated band instead.
    float mid = 4.0 * g * (1.0 - g);
    float luma = dot(sky, float3(0.2126, 0.7152, 0.0722));
    sky = lerp(sky, luma * float3(1.02, 1.0, 0.97), mid * 0.55);

    // Sun glow (forward scattering) and disk.
    float s = saturate(dot(dir, sunDir));
    float3 glow = _SS_SunColor * (pow(s, 5.0) * 0.25 + pow(s, 48.0) * 0.6) * _SS_SkyParams.w;
    float disk = smoothstep(0.99955, 0.99975, dot(dir, sunDir)) * _SS_SkyParams.z;

    float cloud = 0.0;
    float3 cloudColor = 0;
    if (cloudOctaves > 0)
    {
        float light;
        cloud = SS_CloudDensity(dir, cloudOctaves, light);
        cloudColor = lerp(_SS_CloudShadow, _SS_CloudLight, light);
        // Silver lining near the sun.
        cloudColor += _SS_SunColor * pow(s, 8.0) * (1.0 - cloud) * 1.2;
    }

    float3 col = sky + glow * (1.0 - cloud * 0.8);
    col = lerp(col, cloudColor, cloud);
    col += _SS_SunColor * disk * (1.0 - saturate(cloud * 1.5));

    // Haze band so the sky meets the fogged sea without a seam.
    float haze = exp(-max(h, 0.0) * _SS_SkyParams.y) * _SS_SkyParams.x;
    col = lerp(col, _SS_HazeColor + glow * 0.5, saturate(haze));
    if (h < 0.0) col = lerp(col, _SS_HazeColor, saturate(-h * 8.0));
    return col;
}

#endif
