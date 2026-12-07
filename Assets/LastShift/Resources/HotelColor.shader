Shader "LastShift/HotelColor"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Range(0, 1)) = 0
        _Figure ("Character lighting", Float) = 0
        _CastAtlas ("Painted cast", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Glow, _Figure;
            sampler2D _CastAtlas;
            sampler2D _ShiftSightMap;
            sampler2D _ShiftLampMap;
            float4 _ShiftSight;

            struct VertexInput
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 dye : COLOR;
            };

            struct VertexOutput
            {
                float4 position : SV_POSITION;
                half3 worldNormal : TEXCOORD0;
                float2 floorPosition : TEXCOORD1;
                half3 toCamera : TEXCOORD2;
                float2 uv : TEXCOORD3;
                fixed4 dye : COLOR;
            };

            VertexOutput vert(VertexInput input)
            {
                VertexOutput output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.worldNormal = UnityObjectToWorldNormal(input.normal);
                output.toCamera = normalize(WorldSpaceViewDir(input.vertex));
                output.dye = input.dye;
                output.uv = input.uv;
                output.floorPosition = mul(unity_ObjectToWorld, input.vertex).xz;
                return output;
            }

            fixed4 frag(VertexOutput input) : SV_Target
            {
                half3 direction = normalize(half3(-0.44, 0.82, -0.36));
                half n = dot(normalize(input.worldNormal), direction);
                half diffuse = .62 + .22 * smoothstep(-.12, .02, n) + .16 * smoothstep(.53, .68, n);
                half pool = tex2D(_ShiftLampMap, (input.floorPosition + float2(32,24)) / 64).r;
                half lair = step(16.8, input.floorPosition.x) * (1 - step(-.8, input.floorPosition.y));
                half3 lampColor = lerp(half3(1.22,1.08,.88), half3(.80,1.19,1.20), lair);
                half3 illumination = lerp(half3(.80,.86,.99), lampColor, pool) * diffuse;
                half light = 1;
                if (_ShiftSight.w > 0) {
                    float2 delta = input.floorPosition - _ShiftSight.xy;
                    float angle = atan2(delta.y, delta.x + 0.000001) / 6.2831853;
                    float limit = tex2D(_ShiftSightMap, float2(frac(angle), 0.5)).r * _ShiftSight.w;
                    light = lerp(0.09, 1.0, smoothstep(-0.15, 0.45, limit - length(delta)));
                } else if (_ShiftSight.w < 0) light = 0.04;
                if (_Figure > .5) {
                    half3 normal = normalize(input.worldNormal);
                    half3 view = normalize(input.toCamera);
                    half3 key = normalize(view * .63 + half3(-.64, .78, .12));
                    half wrap = saturate((dot(normal, key) + .30) / 1.30);
                    half rim = pow(1 - saturate(dot(view, normal)), 3);
                    half sheen = pow(saturate(dot(normal, normalize(key + view))), 28);
                    half3 fill = lerp(half3(.39,.43,.52), half3(1.15,1.04,.94), wrap);
                    half3 tint = lerp(half3(.99,.99,1), lampColor, pool * .34);
                    if (_Figure > 1.5) {
                        half3 paint = tex2D(_CastAtlas, input.uv).rgb;
                        return fixed4((paint * lerp(half3(.73,.77,.84), half3(1.08,1.04,.98), wrap)
                            * tint + .018 * rim) * light, 1);
                    }
                    half3 surface = input.dye.rgb * fill * tint;
                    surface += (.05 * rim + input.dye.a * .13 * sheen) * half3(1,.85,.72);
                    return fixed4(surface * light, 1);
                }
                return fixed4(_Color.rgb * lerp(illumination, half3(1,1,1), _Glow) * light, 1);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
