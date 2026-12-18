Shader "Endless Hour/Chronovar Embers"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Fracture ("Ember fractures", Range(0,1)) = 0
        _FissureTint ("Fissure tint", Color) = (1,.45,.08,1)
        _Frame ("Atlas pivot and scale", Vector) = (0,0,1,1)
        _Hit ("Hit", Range(0,1)) = 0
        _Ash ("Ash", Range(0,1)) = 0
        _Contrast ("Pose contrast", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            float _Hit, _Ash, _Contrast, _Fracture;
            float4 _Frame, _FissureTint;
            float grain(float2 cell)
            {
                float3 q = frac(cell.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(i.texcoord) * i.color;
                c.rgb = pow(saturate(c.rgb), _Contrast);
                c.a *= smoothstep(.015, .09, c.a);
                // Anchor the fractures to each frame's pivot, not the sheet or the screen.
                if (_Fracture > 0)
                {
                    float2 p = (i.texcoord - _Frame.xy) * _Frame.zw;
                    float fault = p.x + p.y*.52 + .22*sin(p.y*4) + .08*sin(p.y*11) + .035*sin(p.y*29);
                    float seam = abs(frac(fault*.63 + .1) - .5);
                    float vein = 1-smoothstep(.002,.022,seam);
                    float halo = 1-smoothstep(0,.11,seam);
                    float heat = _Fracture * (.24*halo + .76*vein);
                    c.rgb = lerp(c.rgb, _FissureTint.rgb, heat);
                }
                c.rgb = lerp(c.rgb, float3(1,.89,.61), _Hit);
                if (_Ash > 0)
                {
                    float2 p = i.texcoord * 512;
                    float field = .55*grain(floor(p/4)) + .3*grain(floor(p)) + .15*grain(floor(p*3));
                    float edge = field - _Ash;
                    c.rgb = lerp(c.rgb, float3(1,.27,.035), 1-smoothstep(.02,.16,edge));
                    c.rgb = lerp(c.rgb, float3(1,.94,.57), 1-smoothstep(0,.05,edge));
                    c.a *= smoothstep(0,.025,edge);
                }
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
