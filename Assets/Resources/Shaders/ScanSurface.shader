// Detected floor during the back-camera scan (FloorScanner / ScanSurface.cs): a grid of small squares in
// world space that pop in from the plane's centre when it is found, then ripple outwards from the aiming
// spot and twinkle, so the parent can see where the floor is and that the phone is "reading" it.
// Vertex alpha fades the plane's edges; _Fade fades the whole plane in and out.
// Lives in Resources so it is always in the build (loaded with Resources.Load).
Shader "PostureCheck/ScanSurface"
{
    Properties
    {
        _Color ("Colour", Color) = (0.18, 0.83, 0.75, 1)
        _Cell ("Square spacing (m)", Float) = 0.1
        _Fade ("Fade", Float) = 1
        _Born ("Time the plane appeared", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Cell;
            float _Fade;
            float _Born;
            float4 _ScanFocus; // xyz = aiming spot on the floor (world), w = 1 when there is one

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 origin : TEXCOORD1;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                o.color = v.color;
                return o;
            }

            float hash (float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz / _Cell;
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float2 centre = (cell + 0.5) * _Cell;
                float h = hash(cell);

                // Pop-in: a front runs outwards from the plane's centre when it is first found.
                float front = (t - _Born) * 1.6 - distance(centre, i.origin.xz);
                float reveal = saturate(front / 0.25);
                float flash = saturate(1 - abs(front) / 0.2);

                // Ripples from the aiming spot (or the plane's centre when the spot is off this plane).
                bool hasFocus = _ScanFocus.w > 0.5;
                float2 focus = hasFocus ? _ScanFocus.xz : i.origin.xz;
                float df = distance(centre, focus);
                float wave = pow(saturate(sin(df * 9.0 - t * 4.0) * 0.5 + 0.5), 6);
                float twinkle = pow(saturate(sin(t * (1.5 + h * 2.0) + h * 30.0) * 0.5 + 0.5), 8);
                float near = hasFocus ? saturate(1 - df / 0.6) : 0;

                // Square half-size in cell units: breathes with the ripple, grows near the aiming spot.
                float size = (0.16 + 0.14 * wave + 0.07 * twinkle + 0.1 * near + 0.15 * flash) * reveal;
                float box = max(abs(f.x), abs(f.y));
                float aa = fwidth(box) + 1e-4;
                float square = 1 - smoothstep(size - aa, size + aa, box);
                float gridLine = saturate(1 - abs(box - 0.5) / (aa * 1.2)) * reveal;

                float a = square * (0.35 + 0.45 * wave + 0.3 * twinkle + 0.35 * near + 0.5 * flash)
                        + gridLine * 0.12
                        + 0.05 * reveal; // faint fill so the surface reads as an area
                // Far away the squares get too small to read; fade them out.
                a *= 1 - smoothstep(3.0, 6.0, distance(i.world, _WorldSpaceCameraPos));
                a *= i.color.a * _Fade * _Color.a;

                fixed3 c = lerp(_Color.rgb, fixed3(1, 1, 1), saturate(flash * 0.6 + near * 0.35 + twinkle * 0.3));
                return fixed4(c, saturate(a));
            }
            ENDCG
        }
    }
}
