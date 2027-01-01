#ifndef SANCTUARY_GARDEN
#define SANCTUARY_GARDEN
sampler2D _GardenSun;
float4 _GardenScale;
static const float3 gardenLight=float3(-.65,1,.49);
float2 gardenUV(float3 p){return (p.xz-p.y*gardenLight.xz)*_GardenScale.xy+.5;}
half3 sunlight(float3 p,float3 n)
{
    if(_GardenScale.x==0)return 1;
    float2 uv=gardenUV(p+n*.056);
    float2 at=uv/_GardenScale.zw-.5;
    float2 f=frac(at);
    half cover=0;
    [unroll] for(int y=-1;y<=2;y++)
    [unroll] for(int x=-1;x<=2;x++)
    {
        float2 delta=float2(x,y)-f;
        float height=tex2Dlod(_GardenSun,float4(uv+delta*_GardenScale.zw,0,0)).r;
        float2 weight=max(0,2-abs(delta));
        cover+=weight.x*weight.y*smoothstep(.095,.34,height-p.y);
    }
    return 1-half3(.37,.335,.217)*(cover/16);
}
float seedAt(float2 cell)
{
    float3 a=frac(cell.xyx*float3(.1031,.103,.0973));
    a+=dot(a,a.yzx+33.33);
    return frac((a.x+a.y)*a.z);
}
float wash(float2 p)
{
    float2 k=floor(p),f=frac(p);
    f=f*f*(3.-2.*f);
    return lerp(lerp(seedAt(k),seedAt(k+float2(1,0)),f.x),
                lerp(seedAt(k+float2(0,1)),seedAt(k+1),f.x),f.y);
}
// Broken strokes at two scales, with a different grain across the brush.
float strokes(float2 p)
{
    float2 q=float2(p.x+.39*p.y,p.y-.39*p.x)+.49*wash(p*.92);
    float broad=wash(q*float2(2.8,6.1));
    float bristle=wash(q*float2(6,21)+broad*1.6);
    return smoothstep(.27,.71,broad*.52+bristle*.48)-.5;
}
half3 litPaint(half3 paint,float3 pos,float3 n,float grain)
{
    float light=dot(n,normalize(gardenLight));
    float up=saturate(n.y);
    half3 shadow=half3(.68,.625,.643)+half3(.11,.13,.082)*up;
    half3 sun=half3(1.108,1.055,.946);
    float3 rgb=paint*lerp(shadow,sun,smoothstep(-.36,.95,light))+
        lerp(half3(.063,.039,.055),half3(.069,.054,.007),up);
    rgb*=lerp(.69,1,smoothstep(.03,.87,pos.y));
    rgb+=half3(.104,.084,.056)*strokes(pos.xz+pos.y*float2(.64,.91))*(.44+paint.g);
    return (rgb+grain*.026)*sunlight(pos,n);
}
float3 visibleNormal(float3 p)
{
    float3 n=normalize(cross(ddx(p),ddy(p)));
    return dot(n,UNITY_MATRIX_V[2].xyz)<0?-n:n;
}
#endif
