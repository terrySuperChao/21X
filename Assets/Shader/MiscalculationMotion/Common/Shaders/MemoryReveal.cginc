#ifndef MISCALCULATION_MEMORY_REVEAL
#define MISCALCULATION_MEMORY_REVEAL

sampler2D _NoiseTex;
float4 _SeedOffset;
float _Visibility, _FragmentScale, _FragmentSoftness, _FragmentIrregularity, _FringeStrength;

void ApplyMemoryReveal(inout fixed4 baseColor, float2 uv)
{
    float2 p=(uv-.5)*_FragmentScale+.5+_SeedOffset.xy;
    float n=tex2D(_NoiseTex,p).r;
    float n2=tex2D(_NoiseTex,p*2.37+_SeedOffset.zw).g;
    float islands=lerp(n,n*.72+n2*.28,_FragmentIrregularity);
    float threshold=1-_Visibility;
    float mask=smoothstep(threshold-_FragmentSoftness,threshold+_FragmentSoftness,islands);
    float fringe=smoothstep(threshold-_FragmentSoftness*2.1,threshold,islands)*(1-mask)*_FringeStrength;
    baseColor.rgb+=float3(.18,.03,.24)*fringe;
    baseColor.a*=saturate(mask+fringe);
}
#endif
