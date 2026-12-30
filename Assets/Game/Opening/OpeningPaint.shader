// The flat drawing of the opening (OpeningSheet.cs): corners are canvas pixels, y down. Everything is mixed the way the
// approved preview was, in display values: the pictures are imported without the sRGB flag, the canvas has no sRGB flag
// either, and OpeningShow.shader turns the finished picture into the screen's own values once.
Shader "LogistiCore/Opening Paint"
{
    Properties
    {
        [HideInInspector] _Source("Source", Float) = 1
        [HideInInspector] _Target("Target", Float) = 10
    }

    HLSLINCLUDE
    #pragma target 3.0
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

    float4x4 _OpeningCanvas;

    struct Attributes
    {
        float4 position : POSITION;
        float4 color : COLOR;
        float4 uv : TEXCOORD0;
    };

    struct Varyings
    {
        float4 position : SV_POSITION;
        float4 color : COLOR;
        float4 uv : TEXCOORD0;
        float2 canvas : TEXCOORD1;
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        output.position = mul(_OpeningCanvas, float4(input.position.xy, 0.0, 1.0));
        output.color = input.color;
        output.uv = input.uv;
        output.canvas = input.position.xy;
        return output;
    }

    float4 Paint(float3 color, float alpha)
    {
        return float4(color * alpha, alpha);
    }
    ENDHLSL

    SubShader
    {
        Tags { "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend [_Source] [_Target]

        Pass
        {
            // uv.z: how far the light has run over this point (0 not yet, 1 all of it).
            Name "Picture"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_OpeningPicture);
            SAMPLER(sampler_OpeningPicture);

            float4 Frag(Varyings input) : SV_Target
            {
                float4 color = SAMPLE_TEXTURE2D(_OpeningPicture, sampler_OpeningPicture, input.uv.xy);
                float s = input.uv.z;
                float share = s < 0.6 ? 0.72 * saturate(s / 0.6) : lerp(0.72, 0.94, saturate((s - 0.6) / 0.4));
                float3 light = lerp(float3(1.0, 0.863, 0.627), float3(1.0, 0.914, 0.745), saturate((s - 0.6) / 0.4));
                color.rgb = lerp(color.rgb, light, share);
                return Paint(color.rgb * input.color.rgb, color.a * input.color.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Flat"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return Paint(input.color.rgb, input.color.a);
            }
            ENDHLSL
        }

        Pass
        {
            // uv.zw: how much of the width and the height the fading takes.
            Name "Soft"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                float2 side = min(input.uv.xy, 1.0 - input.uv.xy) / input.uv.zw;
                float2 cover = smoothstep(0.0, 1.0, side);
                return Paint(input.color.rgb, input.color.a * cover.x * cover.y);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Dot"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                float d = length(input.uv.xy);
                return Paint(input.color.rgb, input.color.a * saturate((1.0 - d) / max(length(float2(ddx(d), ddy(d))), 1e-5)));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Glow"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return Paint(input.color.rgb, input.color.a * saturate(1.0 - length(input.uv.xy)));
            }
            ENDHLSL
        }

        Pass
        {
            // From one circle (x, y, radius) to another, through four colours at 0, x, y and 1.
            Name "Gradient"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _OpeningFrom;
            float4 _OpeningTo;
            float4 _OpeningStops;
            float4 _OpeningColor0;
            float4 _OpeningColor1;
            float4 _OpeningColor2;
            float4 _OpeningColor3;

            float4 Frag(Varyings input) : SV_Target
            {
                float2 way = _OpeningTo.xy - _OpeningFrom.xy;
                float2 p = input.canvas - _OpeningFrom.xy;
                float grow = _OpeningTo.z - _OpeningFrom.z;
                float a = dot(way, way) - grow * grow;
                float b = dot(p, way) + _OpeningFrom.z * grow;
                float c = dot(p, p) - _OpeningFrom.z * _OpeningFrom.z;
                float s = saturate((b - sqrt(max(0.0, b * b - a * c))) / a);
                float4 color = lerp(_OpeningColor0, _OpeningColor1, saturate(s / _OpeningStops.x));
                color = lerp(color, _OpeningColor2, saturate((s - _OpeningStops.x) / (_OpeningStops.y - _OpeningStops.x)));
                color = lerp(color, _OpeningColor3, saturate((s - _OpeningStops.y) / (1.0 - _OpeningStops.y)));
                // A grain under one step, so the dark blues do not show rings.
                float grain = frac(52.9829189 * frac(dot(floor(input.position.xy), float2(0.06711056, 0.00583715)))) - 0.5;
                return Paint(color.rgb + grain / 255.0, color.a * input.color.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Letter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_OpeningPicture);
            SAMPLER(sampler_OpeningPicture);

            float4 Frag(Varyings input) : SV_Target
            {
                float cover = SAMPLE_TEXTURE2D_BIAS(_OpeningPicture, sampler_OpeningPicture, input.uv.xy, -0.5).a;
                return Paint(input.color.rgb, input.color.a * cover);
            }
            ENDHLSL
        }

        Pass
        {
            // A layer that was painted on its own; its colours are already multiplied by their alpha.
            // uv.zw with w > 0: only inside the circle _OpeningTo.
            Name "Layer"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_OpeningPicture);
            SAMPLER(sampler_LinearClamp);
            float4 _OpeningTo;

            float4 Frag(Varyings input) : SV_Target
            {
                float4 color = SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy) * input.color.a;
                if (input.uv.w > 0.5)
                    color *= saturate(_OpeningTo.z - length(input.canvas - _OpeningTo.xy) + 0.5);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            // uv: the globe's own circle, -1 to 1, y up. _OpeningGlobe: radius in pixels, turn (whole turns), light, alpha.
            Name "Globe"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_OpeningPicture);
            SAMPLER(sampler_OpeningPicture);
            float4 _OpeningGlobe;

            float4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv.xy;
                float d = dot(p, p);
                float3 n = float3(p, sqrt(max(0.0, 1.0 - d)));
                // The axis leans to the right and towards us.
                float2 lean = float2(0.955336, 0.295520);
                float2 nod = float2(0.935897, 0.352274);
                float x1 = n.x * lean.x + n.y * lean.y;
                float y1 = -n.x * lean.y + n.y * lean.x;
                float y2 = y1 * nod.x + n.z * nod.y;
                float z2 = -y1 * nod.y + n.z * nod.x;
                float2 at = float2(atan2(x1, z2) * 0.15915494 + 0.5 + _OpeningGlobe.y, 0.5 + asin(clamp(y2, -1.0, 1.0)) * 0.31830989);
                float2 dx = ddx(at);
                float2 dy = ddy(at);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float3 color = SAMPLE_TEXTURE2D_GRAD(_OpeningPicture, sampler_OpeningPicture, at, dx * 0.7, dy * 0.7).rgb;
                color *= (0.3 + 0.9 * max(0.0, dot(n, float3(-0.46, 0.56, 0.69)))) * _OpeningGlobe.z;

                // The air's light along the rim.
                float2 way = float2(-0.05, 0.06);
                float2 q = p + way;
                float a = dot(way, way) - 0.04;
                float b = dot(q, way) + 0.16;
                float c = dot(q, q) - 0.64;
                float rim = saturate((b - sqrt(max(0.0, b * b - a * c))) / a);
                color += float3(0.549, 0.922, 0.941) * (0.34 * rim * _OpeningGlobe.z);
                float cover = saturate((1.0 - sqrt(d)) * _OpeningGlobe.x + 0.5);
                return Paint(saturate(color), cover * _OpeningGlobe.w);
            }
            ENDHLSL
        }

        Pass
        {
            // A quarter of the size: four readings, each between four points.
            Name "Shrink"
            Blend Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_OpeningPicture);
            SAMPLER(sampler_LinearClamp);
            float4 _OpeningTexel;

            float4 Frag(Varyings input) : SV_Target
            {
                float2 t = _OpeningTexel.xy;
                float4 color = SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy + t * float2(-1.0, -1.0));
                color += SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy + t * float2(1.0, -1.0));
                color += SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy + t * float2(-1.0, 1.0));
                color += SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy + t * float2(1.0, 1.0));
                return color * 0.25;
            }
            ENDHLSL
        }

        Pass
        {
            // _OpeningTexel.xy: one step along the blur; z: its width in steps.
            Name "Blur"
            Blend Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_OpeningPicture);
            SAMPLER(sampler_LinearClamp);
            float4 _OpeningTexel;

            float4 Frag(Varyings input) : SV_Target
            {
                float4 color = SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy);
                float total = 1.0;
                for (int i = 1; i <= 8; i++)
                {
                    float w = exp(-0.5 * i * i / (_OpeningTexel.z * _OpeningTexel.z));
                    float2 away = _OpeningTexel.xy * i;
                    color += w * (SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy + away)
                        + SAMPLE_TEXTURE2D(_OpeningPicture, sampler_LinearClamp, input.uv.xy - away));
                    total += 2.0 * w;
                }

                return color / total;
            }
            ENDHLSL
        }
    }
}
