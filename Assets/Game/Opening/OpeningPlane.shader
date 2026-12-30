// The opening's plane (OpeningPlane.cs) in the truck's colours. It is painted into its own layer with depth: first a
// slightly larger dark hull seen from inside (the line round it), then the plane. x: nose, y: up, z: right wing.
Shader "LogistiCore/Opening Plane"
{
    HLSLINCLUDE
    #pragma target 3.0
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

    float4x4 _OpeningCanvas;
    float4 _PlaneNose;    // w: half length
    float4 _PlaneRoof;    // w: how far the wings are open
    float4 _PlaneRight;   // w: the dark line's width
    float4 _PlaneAt;
    float4 _PlaneCanvas;  // the planet's middle and radius on the canvas; w: the eye's distance
    float4 _PlaneGlow;    // w: how much of the plane is light
    float4 _PlaneTint;    // w: from where to the nose the colours are back

    struct Attributes
    {
        float3 position : POSITION;
        float3 normal : NORMAL;
        float2 part : TEXCOORD0;
    };

    struct Varyings
    {
        float4 position : SV_POSITION;
        float3 local : TEXCOORD0;
        float3 normal : TEXCOORD1;
        float part : TEXCOORD2;
    };

    Varyings Place(Attributes input, bool line_)
    {
        float part = input.part.x;
        float3 m = input.position;
        bool wing = (part > 0.5 && part < 2.5) || part > 4.5;
        if (wing || (part > 3.5 && part < 4.5))
        {
            // Closed, the wings lie along the body.
            float a = abs(input.position.z);
            float open = _PlaneRoof.w;
            m.z = sign(input.position.z) * lerp(min(a, 0.1), a, open);
            m.x -= (1.0 - open) * max(0.0, a - 0.1) * 0.95;
            m.y += (1.0 - open) * 0.03;
        }

        float3 at = _PlaneAt.xyz + (_PlaneNose.xyz * m.x + _PlaneRoof.xyz * m.y + _PlaneRight.xyz * m.z) * _PlaneNose.w;
        float3 normal = normalize(_PlaneNose.xyz * input.normal.x + _PlaneRoof.xyz * input.normal.y + _PlaneRight.xyz * input.normal.z);
        float far = _PlaneCanvas.w - at.z;
        float2 p = at.xy * _PlaneCanvas.w;
        if (line_ && part < 4.5 && !(part > 1.5 && part < 2.5 && input.position.x > 0.342))
            p += normalize(normal.xy + 1e-4) * _PlaneRight.w * far;

        Varyings output;
        output.position = mul(_OpeningCanvas, float4(_PlaneCanvas.xy * far + float2(p.x, -p.y) * _PlaneCanvas.z, 0.0, far));
        #if UNITY_REVERSED_Z
        output.position.z = 0.2;
        #else
        output.position.z = far - 0.4;
        #endif
        output.local = m;
        output.normal = normal;
        output.part = part;
        return output;
    }

    float3 Light(float3 normal)
    {
        return _PlaneGlow.rgb * lerp(float3(0.90, 0.74, 0.50), float3(1.06, 1.06, 1.06),
            smoothstep(-0.5, 0.75, dot(normalize(normal), normalize(float3(-0.42, 0.78, 0.52)))));
    }

    float Glowing(float x)
    {
        return max(_PlaneGlow.w, 1.0 - smoothstep(_PlaneTint.w - 0.22, _PlaneTint.w + 0.22, x));
    }
    ENDHLSL

    SubShader
    {
        Tags { "IgnoreProjector" = "True" }
        ZWrite On
        ZTest LEqual
        Blend Off

        Pass
        {
            Name "Line"
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Varyings Vert(Attributes input)
            {
                return Place(input, true);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(saturate(lerp(float3(0.075, 0.105, 0.14), Light(input.normal), Glowing(input.local.x))), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Body"
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Varyings Vert(Attributes input)
            {
                return Place(input, false);
            }

            float Up(float a, float b, float x)
            {
                return smoothstep(a, b, x);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                const float3 white = float3(0.965, 0.965, 0.945);
                const float3 red = float3(0.80, 0.19, 0.13);
                const float3 teal = float3(0.13, 0.53, 0.58);
                const float3 navy = float3(0.10, 0.23, 0.38);
                const float3 glass = float3(0.07, 0.12, 0.18);
                const float e = 0.006;
                float3 v = input.local;
                float part = input.part;
                float3 color = white;
                if (part < 0.5)
                {
                    float lift = v.x < -0.3 ? 0.1 * pow(max(0.0, (-0.3 - v.x) / 0.7), 1.6) : 0.0;
                    float y = v.y - lift;
                    color = lerp(red, white, Up(-0.062 - e, -0.062 + e, y + max(0.0, v.x - 0.6) * 0.10));
                    float b = v.x + y * 1.05;
                    color = lerp(color, teal, Up(-0.34 - e, -0.34, b) * (1.0 - Up(-0.25, -0.25 + e, b)));
                    color = lerp(color, navy, Up(-0.205 - e, -0.205, b) * (1.0 - Up(-0.135, -0.135 + e, b)));
                    float side = abs(frac(v.x / 0.075) - 0.5) * 0.075;
                    float pane = (1.0 - Up(0.017, 0.021, side)) * (1.0 - Up(0.019, 0.024, abs(y - 0.045)))
                        * Up(-0.078, -0.072, v.x) * (1.0 - Up(0.597, 0.603, v.x));
                    color = lerp(color, float3(0.12, 0.24, 0.34), pane);
                    float front = Up(0.835, 0.843, v.x + max(0.0, y - 0.02) * 0.55) * (1.0 - Up(0.922, 0.93, v.x + y * 0.3)) * Up(0.026, 0.033, y);
                    front *= Up(0.006, 0.011, abs(v.z));
                    front *= Up(0.004, 0.009, abs(abs(v.z) - 0.078));
                    color = lerp(color, glass + float3(0.10, 0.22, 0.28) * Up(0.05, 0.10, y), front);
                }
                else if (part < 1.5)
                {
                    float a = abs(v.z);
                    color = lerp(float3(0.87, 0.895, 0.91), red, Up(0.875, 0.885, a));
                    float flap = abs(v.x - (-0.155 - 0.19 * (a - 0.1)));
                    color *= 1.0 - 0.22 * (1.0 - Up(0.004, 0.009, flap)) * Up(0.18, 0.2, a) * (1.0 - Up(0.82, 0.84, a));
                }
                else if (part < 2.5)
                {
                    color = lerp(white, red, 1.0 - Up(0.0, 0.02, v.x - 0.10));
                    color = lerp(color, float3(0.60, 0.65, 0.70), Up(0.315, 0.325, v.x));
                }
                else if (part < 3.5)
                {
                    color = lerp(red, white, Up(0.27, 0.275, v.y) * (1.0 - Up(0.315, 0.32, v.y)));
                }
                else if (part < 4.5)
                {
                    color = lerp(float3(0.90, 0.91, 0.92), red, Up(0.27, 0.28, abs(v.z)));
                }
                else
                {
                    float2 hub = float2(v.y + 0.142, abs(v.z) - 0.37);
                    float r = length(hub);
                    float blades = step(0.5, frac(atan2(hub.x, hub.y) * 2.8648));
                    color = lerp(float3(0.05, 0.075, 0.105), float3(0.15, 0.20, 0.26), Up(0.0, 0.06, r) * blades);
                    color = lerp(float3(0.62, 0.67, 0.72), color, Up(0.015, 0.019, r));
                }

                float3 n = normalize(input.normal);
                float lit = dot(n, normalize(float3(-0.42, 0.78, 0.52)));
                color *= lerp(float3(0.50, 0.58, 0.74), float3(1.0, 1.0, 1.0), Up(-0.28, 0.32, lit));
                color += float3(0.10, 0.10, 0.08) * Up(0.62, 0.95, lit);
                color += float3(0.30, 0.62, 0.68) * pow(saturate(1.0 - abs(n.z)), 2.6) * 0.42 * Up(-0.6, 0.4, 0.2 - lit);
                color *= _PlaneTint.rgb;
                float back = _PlaneTint.w;
                float near = (v.x - back) / 0.12;
                float edge = back > -1.6 && back < 1.6 ? exp(-near * near) : 0.0;
                color = lerp(color, Light(input.normal), saturate(Glowing(v.x) + edge * 0.5));
                return float4(saturate(color), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Shadow"
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Varyings Vert(Attributes input)
            {
                return Place(input, false);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(0.01, 0.06, 0.09, 1.0);
            }
            ENDHLSL
        }
    }
}
