#ifndef BARRIER_TITLE_INK_INCLUDED
#define BARRIER_TITLE_INK_INCLUDED

sampler2D _NoiseTex;
float4 _TitleProgress; // 文字、第一枚花色、加号、第二枚花色
float4 _TitleBrush;    // xy 随机取样起点，z 为干墨强度

half BarrierInkOpacity(float2 coord)
{
    float part = clamp(floor((coord.y + .5) * .5), 0, 3);
    float2 p = saturate(coord - float2(0, part * 2));
    float grain = _TitleBrush.z;
    float2 offset = _TitleBrush.xy;
    float opacity = 1;
    if (part < .5)
    {
        float t = _TitleProgress.x;
        // 横向拉长的笔丝与宽缓的刷头起伏分开取样，前沿略斜。
        float broad = tex2D(_NoiseTex, p * float2(.16, .105) + offset).b;
        float2 fine = tex2D(_NoiseTex, p * float2(.085, .29) + offset.yx).rg;
        float bristles = (broad - .5) * .23 + (fine.r - .5) * .14 + (p.y - .5) * .075;
        float d = lerp(-.008, 1.008, t) - p.x + grain * bristles * saturate(min(t, 1 - t) * 6);
        // 只在墨锋后留少量干裂，收锋时完全填实，切回原材质不会跳变。
        float dry = smoothstep(.57, .89, fine.g) * (1 - smoothstep(0, .21, d));
        opacity = smoothstep(-.007, .007, d) * (1 - dry * grain * saturate((1 - t) * 6));
    }
    else
    {
        // 印章从中间压实到边缘。加号与两枚花色共用同一帧进度的不同分量。
        float progress = part < 1.5 ? _TitleProgress.y : (part < 2.5 ? _TitleProgress.z : _TitleProgress.w);
        float2 n = tex2D(_NoiseTex, p * .17 + offset + part * .21).rg;
        float radius = length(p - .5) * 1.34;
        float ink = lerp(radius, dot(n, float2(.63, .37)), .32 + grain * .52);
        opacity = smoothstep(ink - .085, ink + .085, progress * 1.18 - .09);
    }
    return opacity;
}
#endif
