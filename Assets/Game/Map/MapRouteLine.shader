// Route lines on the world map (13 Dec). Mesh from MapRouteMesh: each path point is two vertices that the
// vertex stage pushes apart in screen space, so the line keeps a constant pixel width at every zoom. The
// pattern (solid, rail ties, dashes, dots) is measured in screen pixels along the line; _Fill draws the
// line progressively from origin (0) to destination (1). Unlit, transparent, one pass; works under the
// map's 2D renderer like the ribbon lines.
Shader "LogistiCore/Map/RouteLine"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.56, 0.14, 1)
        _WidthPixels ("Width Pixels (1080p)", Float) = 6
        _PeriodPixels ("Period Pixels (1080p)", Float) = 0
        _Duty ("Duty", Range(0, 1)) = 1
        _Pattern ("Pattern (0 solid, 1 ties, 2 dashed, 3 dotted)", Float) = 0
        _Core ("Rail Core Share", Range(0, 1)) = 0.36
        _Fill ("Fill", Range(0, 1.01)) = 1.01
        _Done ("Share Driven", Range(0, 1)) = 0
        _Flow ("Light Running Ahead", Range(0, 1)) = 0
        _Casing ("Dark Edge Pixels (1080p)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _WidthPixels;
                float _PeriodPixels;
                float _Duty;
                float _Pattern;
                float _Core;
                float _Fill;
                float _Done;
                float _Flow;
                float _Casing;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 alongSide : TEXCOORD0;
                float2 tangentOS : TEXCOORD1;
                float2 share : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float alongPx : TEXCOORD0;
                float sidePx : TEXCOORD1;
                float share : TEXCOORD2;
                float halfWidth : TEXCOORD3;
            };

            float ReferenceScale()
            {
                return _ScreenParams.y / 1080.0;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4 c0 = TransformObjectToHClip(v.positionOS);
                float4 c1 = TransformObjectToHClip(v.positionOS + float3(v.tangentOS, 0));
                float w0 = abs(c0.w) < 1e-6 ? 1 : c0.w;
                float w1 = abs(c1.w) < 1e-6 ? 1 : c1.w;
                float2 halfScreen = 0.5 * _ScreenParams.xy;
                float2 p0 = c0.xy / w0 * halfScreen;
                float2 p1 = c1.xy / w1 * halfScreen;
                float2 d = p1 - p0;
                // The tangent is one world unit long, so this is pixels per world unit along the line.
                float pixelsPerWorld = length(d);
                float2 dir = pixelsPerWorld > 1e-5 ? d / pixelsPerWorld : float2(1, 0);
                float2 normal = float2(-dir.y, dir.x);
                float halfWidth = 0.5 * _WidthPixels * ReferenceScale();
                // One extra pixel each side for the soft edge.
                float reach = halfWidth + _Casing * ReferenceScale() + 1.0;
                c0.xy += normal * (v.alongSide.y * reach) / halfScreen * w0;
                o.positionCS = c0;
                o.alongPx = v.alongSide.x * pixelsPerWorld;
                o.sidePx = v.alongSide.y * reach;
                o.share = v.share.x;
                o.halfWidth = halfWidth;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(_Fill - i.share);
                float halfWidth = i.halfWidth;
                float s = abs(i.sidePx);
                float edge = saturate(halfWidth - s + 0.5);
                float period = max(1.0, _PeriodPixels * ReferenceScale());
                float cycle = i.alongPx / period;
                float phase = cycle - floor(cycle);
                float shape = edge;

                if (_Pattern > 2.5)
                {
                    // Dotted (air): round dots as wide as the line, one per cycle.
                    float x = (phase - 0.5) * period;
                    shape = saturate(halfWidth - length(float2(x, s)) + 0.5);
                }
                else if (_Pattern > 1.5)
                {
                    // Dashed (sea): the first _Duty of each cycle, with soft dash ends.
                    float a = phase * period;
                    float dash = saturate(min(a, _Duty * period - a) + 0.5);
                    shape = edge * dash;
                }
                else if (_Pattern > 0.5)
                {
                    // Rail: a narrow rail with full-width cross ties (sleepers).
                    float core = saturate(halfWidth * _Core - s + 0.5);
                    float a = phase * period;
                    float tie = saturate(min(a, _Duty * period - a) + 0.5) * edge;
                    shape = max(core, tie * 0.85);
                }

                float3 color = _Color.rgb;
                float alpha = _Color.a * shape;
                // The road already driven stays as a quiet trace; light runs along the road still ahead.
                float ahead = saturate((i.share - _Done) * 4000.0 + 0.5);
                alpha *= lerp(0.42, 1.0, ahead);
                float run = frac(i.alongPx / (230.0 * ReferenceScale()) - _Time.y * 0.40);
                float light = smoothstep(0.62, 0.90, run) * smoothstep(0.96, 0.90, run);
                color = lerp(color, float3(1.0, 0.88, 0.62), light * ahead * _Flow * 0.75);
                // A dark edge under the line, so it lifts off the map.
                float edgePx = _Casing * ReferenceScale();
                float casing = edgePx > 0.0 ? saturate(halfWidth + edgePx - s + 0.5) * 0.55 * lerp(0.5, 1.0, ahead) : 0.0;
                float under = casing * (1.0 - alpha);
                float whole = alpha + under;
                return half4(whole > 0.001 ? (color * alpha + float3(0.012, 0.035, 0.065) * under) / whole : color, whole);
            }
            ENDHLSL
        }
    }
}
