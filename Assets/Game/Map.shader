// Unlit map shader (baked colours) that can still be darkened and lit by the torch.
Shader "Game/Map"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            float4 _MapTint, _TorchPos, _TorchDir, _Grade;   // _Grade: x saturation, y colour steps
            struct In { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 world : TEXCOORD1; UNITY_FOG_COORDS(2) UNITY_VERTEX_OUTPUT_STEREO };
            V vert(In i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_OUTPUT(V, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(i.vertex);
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                o.color = i.color;
                o.world = mul(unity_ObjectToWorld, i.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(V i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color * i.color;
                clip(c.a - 0.5);
                float3 light = _MapTint.rgb;
                float3 d = i.world - _TorchPos.xyz;
                float len = length(d);
                light += _TorchDir.w * smoothstep(0.82, 0.95, dot(d / len, _TorchDir.xyz)) * saturate(1 - len / 20) * 1.6;
                c.rgb *= light;
                float grey = dot(c.rgb, float3(0.3, 0.59, 0.11));
                c.rgb = max(0, lerp(grey.xxx, c.rgb, _Grade.x));
                if (_Grade.y > 0)   // few colours with dithering, like an old console
                {
                    float2 px = floor(i.pos.xy);
                    float dither = frac(dot(px, float2(0.5, 0.25))) - 0.375;
                    float3 v = floor(sqrt(c.rgb) * _Grade.y + 0.5 + dither) / _Grade.y;
                    c.rgb = v * v;
                }
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
