// The six-sided skybox with distant mountain ranges painted onto its horizon (see HorizonBackdrop.cs).
// It draws the six sky faces exactly like Unity's "Skybox/6 Sided" (same properties, same faces, same tint and
// exposure), then lays up to two seamless panorama strips over them by compass direction and elevation. Because the
// mountains are part of the sky, they sit on the sky's own sea line from every camera angle (the orthographic game
// camera included), get dimmer with the sky at night, and the islands and water are drawn in front as usual.
Shader "Nature Paradise/Skybox With Horizon"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (.5, .5, .5, .5)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1.0
        _Rotation ("Rotation", Range(0, 360)) = 0
        [NoScaleOffset] _FrontTex ("Front [+Z]   (HDR)", 2D) = "grey" {}
        [NoScaleOffset] _BackTex ("Back [-Z]   (HDR)", 2D) = "grey" {}
        [NoScaleOffset] _LeftTex ("Left [+X]   (HDR)", 2D) = "grey" {}
        [NoScaleOffset] _RightTex ("Right [-X]   (HDR)", 2D) = "grey" {}
        [NoScaleOffset] _UpTex ("Up [+Y]   (HDR)", 2D) = "grey" {}
        [NoScaleOffset] _DownTex ("Down [-Y]   (HDR)", 2D) = "grey" {}

        [NoScaleOffset] _FarMap ("Far ranges (RGBA panorama)", 2D) = "clear" {}
        // x: repeats around the compass, y: elevation of the bottom edge, z: degrees spanned, w: compass turn (0..1)
        _FarPlace ("Far placement", Vector) = (3, -1, 15, 0)
        [NoScaleOffset] _NearMap ("Near hills (RGBA panorama)", 2D) = "clear" {}
        _NearPlace ("Near placement", Vector) = (4, -1.5, 11, 0.37)
        _NearOn ("Near hills on", Float) = 0
        // Below the far range the sky's own dark sea is replaced by a calm lake that mirrors the mountains.
        _WaterLine ("Shore line, as a fraction of the far strip's height", Range(0, 0.5)) = 0.1
        _WaterShore ("Water by the far shore", Color) = (0.56, 0.72, 0.78, 1)
        _WaterDeep ("Water nearer by", Color) = (0.13, 0.42, 0.52, 1)
        _WaterFade ("Degrees from shore to near water", Float) = 14
        _Mirror ("Mirror strength", Range(0, 1)) = 0.45
        // Between the shore and the sky's own sea line the sky is a dark band; it becomes pale haze behind the peaks.
        _HazeTop ("Elevation where the haze meets the sky", Float) = -1.5
        _HazeLow ("Haze at the shore", Color) = (0.7, 0.82, 0.86, 1)
        _HazeHigh ("Haze at the top", Color) = (0.8, 0.9, 0.95, 1)
        // Toon clouds drifting slowly around the horizon, over the peaks.
        _CloudLow ("Cloud band bottom (degrees)", Float) = -9
        _CloudHigh ("Cloud band top (degrees)", Float) = 16
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.45
        _CloudCells ("Cloud cells around the compass", Float) = 40
        _CloudScale ("Degrees per cloud cell upward", Float) = 3.5
        _CloudSpeed ("Cloud drift (cells per second)", Float) = 0.035
        _CloudLight ("Cloud lit side", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud shaded side", Color) = (0.72, 0.8, 0.9, 1)
        _CloudAlpha ("Cloud opacity", Range(0, 1)) = 0.95
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        CGINCLUDE
        #include "UnityCG.cginc"

        half4 _Tint;
        half _Exposure;
        float _Rotation;
        sampler2D _FarMap;
        sampler2D _NearMap;
        float4 _FarPlace;
        float4 _NearPlace;
        float _NearOn;
        float _WaterLine;
        half4 _WaterShore;
        half4 _WaterDeep;
        float _WaterFade;
        float _Mirror;
        float _HazeTop;
        half4 _HazeLow;
        half4 _HazeHigh;
        float _CloudLow;
        float _CloudHigh;
        float _CloudCover;
        float _CloudCells;
        float _CloudScale;
        float _CloudSpeed;
        half4 _CloudLight;
        half4 _CloudShade;
        half _CloudAlpha;

        float Hash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        // Value noise that wraps every `period` cells across, so the clouds have no seam at the compass seam.
        float WrappedNoise(float2 p, float period)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float x0 = fmod(i.x, period), x1 = fmod(i.x + 1.0, period);
            float a = Hash(float2(x0, i.y)), b = Hash(float2(x1, i.y));
            float c = Hash(float2(x0, i.y + 1.0)), d = Hash(float2(x1, i.y + 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        // How cloudy it is at compass fraction u (0..1) and elevation e (degrees): 0 clear, 1 inside a cloud.
        float CloudAt(float u, float e)
        {
            float band = smoothstep(_CloudLow, _CloudLow + 4.0, e) * (1.0 - smoothstep(_CloudHigh - 7.0, _CloudHigh, e));
            if (band <= 0.0) return 0.0;
            float2 p = float2(u * _CloudCells + _Time.y * _CloudSpeed + 1000.0, e / _CloudScale + 50.0);
            float period = _CloudCells, sum = 0.0, amp = 0.5;
            [unroll] for (int o = 0; o < 4; o++)
            {
                sum += amp * WrappedNoise(p, period);
                p = p * 2.0 + float2(0.0, 17.1);
                period *= 2.0;
                amp *= 0.5;
            }
            // Puffy tops: the cloud gets thinner towards the top of the band.
            float threshold = lerp(0.98, 0.5, _CloudCover);
            return smoothstep(threshold, threshold + 0.05, sum * band);
        }

        float3 RotateAroundYInDegrees(float3 vertex, float degrees)
        {
            float alpha = degrees * UNITY_PI / 180.0;
            float sina, cosa;
            sincos(alpha, sina, cosa);
            float2x2 m = float2x2(cosa, -sina, sina, cosa);
            return float3(mul(m, vertex.xz), vertex.y).xzy;
        }

        struct appdata_t
        {
            float4 vertex : POSITION;
            float2 texcoord : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct v2f
        {
            float4 vertex : SV_POSITION;
            float2 texcoord : TEXCOORD0;
            float3 direction : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        v2f vert(appdata_t v)
        {
            v2f o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 rotated = RotateAroundYInDegrees(v.vertex.xyz, _Rotation);
            o.vertex = UnityObjectToClipPos(rotated);
            o.texcoord = v.texcoord;
            // The sky cube sits around the camera: its (rotated) vertex is the world direction of the view ray.
            o.direction = rotated;
            return o;
        }

        // One panorama strip: the colour and coverage at this view direction (no mip maps, so the compass seam
        // does not show as a thin line).
        half4 Strip(sampler2D map, float4 place, float3 dir)
        {
            float v = (degrees(asin(clamp(dir.y, -1.0, 1.0))) - place.y) / place.z;
            if (v <= 0.0 || v >= 1.0) return 0;
            float u = (atan2(dir.x, dir.z) / (2.0 * UNITY_PI) + 0.5 + place.w) * place.x;
            return tex2Dlod(map, float4(u, v, 0, 0));
        }

        half4 skybox_frag(v2f i, sampler2D smp, half4 smpDecode)
        {
            half4 tex = tex2D(smp, i.texcoord);
            half3 c = DecodeHDR(tex, smpDecode);
            float3 dir = normalize(i.direction);
            float elevation = degrees(asin(clamp(dir.y, -1.0, 1.0)));
            float shore = _FarPlace.y + _WaterLine * _FarPlace.z;
            if (elevation < shore)
            {
                float t = saturate((shore - elevation) / _WaterFade);
                half3 water = lerp(_WaterShore.rgb, _WaterDeep.rgb, sqrt(t));
                // The mountains mirrored in the lake, wobbling a little with the ripples and fading nearer by.
                float u = atan2(dir.x, dir.z) / (2.0 * UNITY_PI);
                float mirrored = 2.0 * shore - elevation + sin(u * 2400.0 + elevation * 9.0) * 0.08;
                float2 across = normalize(dir.xz + 1e-6);
                float s, k;
                sincos(radians(mirrored), s, k);
                half4 image = Strip(_FarMap, _FarPlace, float3(across.x * k, s, across.y * k));
                water = lerp(water, image.rgb * water * 1.6, image.a * _Mirror * (1.0 - t));
                c = water;
            }
            else if (elevation < _HazeTop + 1.5)
            {
                half3 haze = lerp(_HazeLow.rgb, _HazeHigh.rgb, saturate((elevation - shore) / max(0.1, _HazeTop - shore)));
                c = lerp(c, haze, 1.0 - smoothstep(_HazeTop - 0.5, _HazeTop + 1.5, elevation));
            }
            half4 far = Strip(_FarMap, _FarPlace, dir);
            c = lerp(c, far.rgb, far.a);
            if (_NearOn > 0.5)
            {
                half4 near = Strip(_NearMap, _NearPlace, dir);
                c = lerp(c, near.rgb, near.a);
            }
            // Clouds over the mountains: lit where the sky above is clear, shaded underneath (toon, two tones).
            if (elevation > _CloudLow && elevation < _CloudHigh)
            {
                float u = frac(atan2(dir.x, dir.z) / (2.0 * UNITY_PI) + 0.5);
                float cloud = CloudAt(u, elevation);
                if (cloud > 0.0)
                {
                    float above = CloudAt(u, elevation + 0.9);
                    half3 tone = lerp(_CloudLight.rgb, _CloudShade.rgb, smoothstep(0.4, 0.6, above));
                    c = lerp(c, tone, cloud * _CloudAlpha);
                }
            }
            c = c * _Tint.rgb * unity_ColorSpaceDouble.rgb;
            c *= _Exposure;
            return half4(c, 1);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _FrontTex;
            half4 _FrontTex_HDR;
            half4 frag(v2f i) : SV_Target { return skybox_frag(i, _FrontTex, _FrontTex_HDR); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _BackTex;
            half4 _BackTex_HDR;
            half4 frag(v2f i) : SV_Target { return skybox_frag(i, _BackTex, _BackTex_HDR); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _LeftTex;
            half4 _LeftTex_HDR;
            half4 frag(v2f i) : SV_Target { return skybox_frag(i, _LeftTex, _LeftTex_HDR); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _RightTex;
            half4 _RightTex_HDR;
            half4 frag(v2f i) : SV_Target { return skybox_frag(i, _RightTex, _RightTex_HDR); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _UpTex;
            half4 _UpTex_HDR;
            half4 frag(v2f i) : SV_Target { return skybox_frag(i, _UpTex, _UpTex_HDR); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _DownTex;
            half4 _DownTex_HDR;
            half4 frag(v2f i) : SV_Target { return skybox_frag(i, _DownTex, _DownTex_HDR); }
            ENDCG
        }
    }
    Fallback "Skybox/6 Sided"
}
