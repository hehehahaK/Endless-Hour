Shader "Endless Hour/Chronovar Flame"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct FragmentInput
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            FragmentInput vert(appdata_base v)
            {
                FragmentInput o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // Reconstruct the center line from local coordinates so the
                // widening cone has no diagonal seam across its triangles.
                o.uv = v.vertex.xy;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(cell), hash(cell + float2(1,0)), f.x),
                            lerp(hash(cell + float2(0,1)), hash(cell + 1), f.x), f.y);
            }

            fixed4 frag(FragmentInput i) : SV_Target
            {
                float x = saturate(i.uv.x / 1.4);
                float y = i.uv.y / lerp(.06, .6, x);
                float t = _Time.y;
                float2 flow = float2(11*x - 12*t, 3*y - .65*t);
                float curl = noise(flow) - .5;
                float wisps = noise(flow * 2.7 + curl * 2);
                float edge = abs(y + .38*x*curl);
                float heat = saturate(1.27 - .77*x - .8*edge + .8*curl + .5*(wisps-.5));
                float3 color = lerp(float3(.78,.055,.012), float3(1,.48,.035), smoothstep(.08,.52,heat));
                color = lerp(color, float3(1,.97,.7), smoothstep(.5,.91,heat));
                // Feather the jet into tongues of flame inside the damage cone.
                float tips = smoothstep(.78,1,x) * (.7 + .45*edge - .45*wisps - .6*curl);
                float opacity = (.32 + .68*smoothstep(.03,.27,heat)) *
                    (1-smoothstep(.6,1.03,abs(y) + .25*curl)) * saturate(1-tips);
                opacity *= 1-smoothstep(.965,1,x);
                return fixed4(color, opacity);
            }
            ENDCG
        }
    }
}
