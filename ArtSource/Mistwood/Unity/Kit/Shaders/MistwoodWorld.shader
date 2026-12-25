// Lanternwake - MistwoodWorld
// Walls, roofs, wood, cloth: every solid thing in Mistwood in one material. The model says which texture, tint and moss each
// part has (see unity_pack.py), so a whole house draws in one go. Real materials: painted colour, bumps and shine.
Shader "Lanternwake/MistwoodWorld"
{
    Properties
    {
        [NoScaleOffset] _Colours ("Colours", 2DArray) = "" {}
        [NoScaleOffset] _Normals ("Normals", 2DArray) = "" {}
        [NoScaleOffset] _Masks ("Masks", 2DArray) = "" {}
        [NoScaleOffset] _MistNoise ("Soft noise", 2D) = "gray" {}
        _Bump ("Bump strength", Range(0, 2)) = 0.9
        _Moss ("Moss", Range(0, 1.5)) = 0.7
        _Glow ("Glow", Range(0, 6)) = 2.2
        _Indoor ("Indoors (1 = a room)", Range(0, 1)) = 0
        [Toggle(_TOON)] _Toon ("Anime toon light", Float) = 0
        _Ink ("Ink lines (toon only)", Range(0, 1)) = 0
        [Toggle(_CUT)] _Cut ("Pictures with holes (lace, nets, vines)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off      // both sides are drawn, so nothing is ever see-through from behind or below (Jovan, 24 Dec)

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma shader_feature_local_fragment _CUT
            #pragma shader_feature_local_fragment _TOON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodWorld.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma target 4.5
            #pragma shader_feature_local_fragment _CUT
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodWorld.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma target 4.5
            #pragma shader_feature_local_fragment _CUT
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodWorld.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormalsFrag
            #pragma target 4.5
            #pragma shader_feature_local_fragment _CUT
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodWorld.hlsl"
            #include "Assets/Shaders/Mistwood/MistwoodPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
