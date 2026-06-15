Shader "Custom/Terrain"
{
    Properties
    {
        _GrassTexture ("Grass Texture", 2D) = "white" {}
        _GrassTiling ("Grass Tiling", Float) = 0.1
        _RockTexture ("Rock Texture", 2D) = "white" {}
        _RockTiling ("Rock Tiling", Float) = 0.1
        _RoadTexture ("Road Texture", 2D) = "white" {}
        _RoadTiling ("Road Tiling", Float) = 1
        _GrassSlopeThreshold ("Grass Slope Threshold", Range(0,1)) = .5
        _GrassBlendAmount ("Grass Blend Amount", Range(0,1)) = .5
        _RoadMask ("Road Mask", 2D) = "black" {}
        _TerrainWorldPos ("Terrain World Position", Vector) = (0,0,0,0)
        _TerrainSize ("Terrain Size", Vector) = (512,50,512,0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS  : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float4 shadowCoord  : TEXCOORD2;
            };

            TEXTURE2D(_RoadTexture); SAMPLER(sampler_RoadTexture);
            TEXTURE2D(_RoadMask);    SAMPLER(sampler_RoadMask);
            TEXTURE2D(_GrassTexture); SAMPLER(sampler_GrassTexture);
            TEXTURE2D(_RockTexture);  SAMPLER(sampler_RockTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassTexture_ST;
                float4 _RockTexture_ST;
                float4 _TerrainWorldPos;
                float4 _TerrainSize;
                float4 _RoadTexture_ST;
                float  _GrassSlopeThreshold;
                float  _GrassBlendAmount;
                float  _RoadTiling;
                float  _GrassTiling;
                float  _RockTiling;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS  = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS    = TransformObjectToWorldNormal(IN.normalOS);
                OUT.shadowCoord = TransformWorldToShadowCoord(OUT.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
  
                float slope            = 1.0 - normalize(IN.normalWS).y;
                float grassBlendHeight = _GrassSlopeThreshold * (1.0 - _GrassBlendAmount);
                float grassWeight      = 1.0 - saturate((slope - grassBlendHeight) / (_GrassSlopeThreshold - grassBlendHeight));

                float2 grassTexUV = IN.positionWS.xz * _GrassTiling;
                float2 rockTexUV  = IN.positionWS.xz * _RockTiling;
                half4 grassSample = SAMPLE_TEXTURE2D(_GrassTexture, sampler_GrassTexture, grassTexUV);
                half4 rockSample  = SAMPLE_TEXTURE2D(_RockTexture,  sampler_RockTexture,  rockTexUV);

                half4 terrainColour = grassSample * grassWeight + rockSample * (1.0 - grassWeight);

                float2 roadUV = float2(
                    (IN.positionWS.x - _TerrainWorldPos.x) / _TerrainSize.x,
                    (IN.positionWS.z - _TerrainWorldPos.z) / _TerrainSize.z
                );
                float roadMask = SAMPLE_TEXTURE2D(_RoadMask, sampler_RoadMask, roadUV).r;

       
                float2 roadTexUV  = IN.positionWS.xz * _RoadTiling;
                half4  roadSample = SAMPLE_TEXTURE2D(_RoadTexture, sampler_RoadTexture, roadTexUV);
                half4  roadColour = roadSample;

             
                half4 albedo = lerp(terrainColour, roadColour, roadMask);

             
                Light mainLight    = GetMainLight(IN.shadowCoord);
                half3 lightDir     = normalize(mainLight.direction);
                half3 normalWS     = normalize(IN.normalWS);
                half  NdotL        = saturate(dot(normalWS, lightDir));
                half3 lighting     = mainLight.color * mainLight.shadowAttenuation * NdotL;

      
                half3 ambient = SampleSH(normalWS);

                half3 finalColor = albedo.rgb * (lighting + ambient);
                return half4(finalColor, 1);
            }

            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}