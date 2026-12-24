// Sprites/Default plus a cool rim on dark silhouette pixels and a slight lift of crushed armor blacks.
// Lives under Resources so Atreus5 can load it by path and builds always include it.
Shader "Endless Hour/Atreus Rim"
{
    Properties
    {
        [PerRendererData] _VisualPose ("Stretch, lean, flash, unused", Vector) = (0,0,0,0)
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _RimColor ("Rim colour (a = strength)", Color) = (.57,.59,.72,.38)
        _RimTexels ("Rim width in texels", Float) = 1
        _RimPixels ("Minimum rim width in screen pixels", Float) = 1
        _Lift ("Dark value lift", Color) = (.012,.012,.024,0)
    }
    SubShader
    {
        Tags { "DisableBatching"="True" "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex PoseVert
            #pragma fragment frag
            // fwidth needs derivatives; older targets take the Fallback below.
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float4 _VisualPose;
            v2f PoseVert(appdata_t v)
            {
                float sy = max(.9, 1 + _VisualPose.x);
                v.vertex.x = v.vertex.x / sy + v.vertex.y * _VisualPose.y;
                v.vertex.y *= sy;
                return SpriteVert(v);
            }

            float4 _MainTex_TexelSize, _RimColor, _Lift;
            float _RimTexels, _RimPixels;

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = SampleSpriteTexture(i.texcoord);
                // Maintain a thin steel edge as the arena camera zooms out.
                float2 d = max(_MainTex_TexelSize.xy * _RimTexels, fwidth(i.texcoord) * _RimPixels);
                float up = SampleSpriteTexture(i.texcoord + float2(0, d.y)).a;
                float down = SampleSpriteTexture(i.texcoord - float2(0, d.y)).a;
                float left = SampleSpriteTexture(i.texcoord - float2(d.x, 0)).a;
                float right = SampleSpriteTexture(i.texcoord + float2(d.x, 0)).a;
                // Mostly a top/side light, so feet on the floor stay grounded.
                float open = saturate((1 - up) + .7 * (2 - left - right) + .35 * (1 - down));
                float luma = dot(tex.rgb, float3(.299, .587, .114));
                float dark = 1 - smoothstep(.12, .42, luma);
                tex.rgb += _Lift.rgb * dark;
                tex.rgb = lerp(tex.rgb, _RimColor.rgb, open * dark * _RimColor.a);
                // Vertex colour after the grade so dodge/damage/empower tints and flicker still apply.
                fixed4 c = tex * i.color;
                c.rgb = lerp(c.rgb, fixed3(1, .94, .82), saturate(_VisualPose.z));
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
