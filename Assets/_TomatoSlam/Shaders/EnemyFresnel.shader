// Fresnel rim glow for enemy fighters (URP). Added by EnemyHighlight as an extra material on each enemy's renderers.
// It draws the fighter again as a slightly bigger, additive "shell": see-through where the surface faces the camera,
// glowing towards the edges. Tune it on Assets/_TomatoSlam/Resources/Materials/EnemyFresnel.mat.
Shader "TomatoSlam/Enemy Fresnel"
{
    Properties
    {
        [HDR] _RimColor ("Rim Colour", Color) = (1, 0.82, 0.08, 1)
        _RimPower ("Rim Width (lower = wider)", Range(0.5, 8)) = 2.0
        _RimIntensity ("Brightness", Range(0, 6)) = 2.4
        _Inflate ("Glow Outset (metres)", Range(0, 0.05)) = 0.01
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 5
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "EnemyFresnel"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half _RimPower;
                half _RimIntensity;
                float _Inflate;
                half _PulseSpeed;
                half _PulseAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz) + normalWS * _Inflate;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = normalWS;
                o.positionWS = positionWS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);
                half pulse = 1.0h - _PulseAmount + _PulseAmount * (0.5h + 0.5h * sin(_Time.y * _PulseSpeed));
                return half4(_RimColor.rgb * rim * _RimIntensity * pulse, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
