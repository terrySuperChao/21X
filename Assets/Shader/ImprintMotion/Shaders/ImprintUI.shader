Shader "Miscalculation/Imprint/UI" {
 Properties { [PerRendererData] _MainTex("Sprite",2D)="white"{} _Arrival("Arrival",2D)="white"{} _Color("Tint",Color)=(1,1,1,1) _StencilComp("Stencil Comparison",Float)=8 _Stencil("Stencil ID",Float)=0 _StencilOp("Stencil Operation",Float)=0 _StencilWriteMask("Stencil Write Mask",Float)=255 _StencilReadMask("Stencil Read Mask",Float)=255 _ColorMask("Color Mask",Float)=15 }
 SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False"}
 Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
 Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
 Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
 #include "UnityCG.cginc"
 #include "UnityUI.cginc"
 struct appdata {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float4 fx:TEXCOORD1;float2 face:TEXCOORD2;float2 largeUV:TEXCOORD3;};
 struct v2f {float4 vertex:SV_POSITION;fixed4 color:COLOR;float2 uv:TEXCOORD0;float4 fx:TEXCOORD1;float4 world:TEXCOORD2;float face:TEXCOORD3;float2 cornerUV:TEXCOORD4;float2 largeUV:TEXCOORD5;};
 sampler2D _MainTex,_Arrival;fixed4 _Color;float4 _ClipRect;
 float4 _FlowProgress;float _BackgroundIntensity,_OrangeBreathPeriod,_OrangeBreathStrength;
 float _MotionTime,_Reduced,_QualityEnabled,_FlowEnabled,_PurplePeriod,_PurpleStrength,_OrangePeriod,_OrangeDuration,_OrangeStrength,_FullInterval,_HalfInterval,_FlowDuration,_FlowStrength,_HalfStrength,_FlowWidth;
 v2f vert(appdata v){v2f o;o.world=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;o.fx=v.fx;o.face=v.face.x;o.cornerUV=v.face;o.largeUV=v.largeUV;return o;}
 fixed4 frag(v2f i):SV_Target {
   fixed4 c=tex2D(_MainTex,i.uv)*i.color;
   if(i.fx.x<7.5){if(i.fx.w>1.5)c.a*=1-smoothstep(-.08,.03,i.face);else if(i.fx.w>.5)c.a*=smoothstep(-.03,.08,i.face);}float gain=0;
   float angle=frac(atan2(i.uv.y-.5,i.uv.x-.5)/6.2831853+.5);
   if(_Reduced<.5&&_QualityEnabled>.5){
     if(i.fx.x>3.5&&i.fx.x<4.5)gain=_PurpleStrength*(.5+.5*sin(_MotionTime*6.2831853/_PurplePeriod+angle*18.8496+i.fx.y));
     if(i.fx.x>4.5&&i.fx.x<5.5){gain=_OrangeBreathStrength*(.5+.5*sin(_MotionTime*6.2831853/_OrangeBreathPeriod+angle*18.8496+i.fx.y));float t=fmod(_MotionTime+i.fx.y,_OrangePeriod);float d=abs(angle-t/_OrangeDuration);d=min(d,1-d);gain+=t<_OrangeDuration?_OrangeStrength*saturate(1-d/.09):0;}
   }
   if(i.fx.x>.5&&i.fx.x<1.5){
     float full=i.fx.z;float interval=lerp(_HalfInterval,_FullInterval,full);float t=i.fx.y<.5?_FlowProgress.x:(i.fx.y<1.5?_FlowProgress.y:_FlowProgress.z);
     float2 mapUV=float2((i.uv.x+i.fx.y)/3,(i.uv.y+1-full)/2);float arrival=tex2D(_Arrival,mapUV).r;float pulse=saturate(1-abs(arrival-t)/_FlowWidth)*step(t,1.15);
     float power=_FlowEnabled*(1-_Reduced)*pulse*_FlowStrength*lerp(_HalfStrength,1,full);
     c.a*=.8+power;c.rgb=lerp(c.rgb,float3(.9,.97,1),power*.45);
   }
   if(i.fx.x>5.5&&i.fx.x<6.5)c.a=saturate(c.a*_BackgroundIntensity);
   c.rgb=saturate(c.rgb*(1+gain));c.a=saturate(c.a*(1+gain*2));
   #ifdef UNITY_UI_CLIP_RECT
   c.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
   #endif
   return c;
 }
 ENDCG }
 }
}
