using UnityEngine;
using static UnityEngine.Mathf;
using System.Collections.Generic;
[DisallowMultipleComponent]
public sealed class TorrentFX : MonoBehaviour {
 public Transform mouth;
 public Shader foam;
 public float reach=4.1f;
 Mesh water;
 ParticleSystem[] spray=new ParticleSystem[2];
 ParticleSystem.Particle[][] buf=new ParticleSystem.Particle[2][];
 int[] num=new int[2];
 List<Vector3> points=new List<Vector3>();
 List<Color> colors=new List<Color>();
 List<int> tris=new List<int>();
 List<Vector2> uv=new List<Vector2>();
 Color cyan=new Color(.04f,.68f,1),ice=new Color(.72f,1,1);
 Material[] mats=new Material[3];
 public void Setup(){
  if(water)return;
  for(int i=0;i<3;i++){
   var go=new GameObject("Torrent "+i);go.transform.SetParent(transform,false);go.layer=gameObject.layer;
   var mat=mats[i]=new Material(foam);mat.SetFloat("mode",i);
   if(i==2){water=new Mesh();water.MarkDynamic();go.AddComponent<MeshFilter>().sharedMesh=water;go.AddComponent<MeshRenderer>().sharedMaterial=mat;continue;}
   var ps=spray[i]=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=ps.main;main.maxParticles=1800;main.scalingMode=ParticleSystemScalingMode.Hierarchy;main.playOnAwake=false;
   var em=ps.emission;em.enabled=false;ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
   buf[i]=new ParticleSystem.Particle[1800];
  }
 }
 void OnDestroy()
 {
     foreach(var mat in mats) if(mat) Destroy(mat);
     if(water) Destroy(water);
 }
 bool showing;
 void OnDisable()
 {
     Clear();
 }
 void Clear()
 {
     if(!showing) return;
     showing=false;
     if(water) water.Clear();
     foreach(var system in spray) if(system) system.Clear();
 }
 // Reuse a deterministic sequence so droplets travel coherently without per-frame allocations.
 uint seed;
 float R()
 {
     seed=unchecked(1664525u*seed+1013904223u);
     return (seed>>8)*(1f/16777216f);
 }
 void Dot(Vector3 p,float r,Color c,float a,int j=0){
  if(r<=0||a<=.002f||num[j]>=1800)return;
  c.a=Clamp01(a);buf[j][num[j]++]=new ParticleSystem.Particle{position=p,startSize=r,startColor=c,startLifetime=1,remainingLifetime=1,randomSeed=9};}
 static float E(float a,float b,float t)=>SmoothStep(0,1,Clamp01((t-a)/(b-a)));
 static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
 void Line(Vector3 a,Vector3 b,float u,Color c,float intensity,int i){
  int n=points.Count;points.Add(a);points.Add(b);uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,1));
  var dark=cyan;dark.a=intensity;c.a=intensity;colors.Add(dark);colors.Add(c);
  if(i>0){tris.Add(n-2);tris.Add(n-1);tris.Add(n);tris.Add(n);tris.Add(n-1);tris.Add(n+1);}
 }
 public void Sample(float t){
  if(!mouth || !foam || t<0 || t>=2.4f){ Clear(); return; }
  showing=true; Setup();num[0]=num[1]=0;points.Clear();colors.Clear();tris.Clear();uv.Clear();
  Vector3 src=transform.InverseTransformPoint(mouth.position),end=V(0,.035f,reach);
  float charge=E(.04f,.87f,t)*(1-E(1.03f,1.22f,t)),jet=E(.98f,1.12f,t)*(1-E(1.93f,2.03f,t));
  float a=t-1.04f,impact=E(.15f,.26f,a)*(1-E(1.05f,1.39f,a));
  float lo=Clamp01((a-.9f)*5),hi=Clamp01(a*5);
  seed=729;
  Dot(src,charge*1.8f+jet*1.38f,cyan,.85f,1);Dot(src,.49f*charge,ice,1);
  for(int j=0;j<3;j++){
   for(int i=0;i<=60;i++){
    float u=i/60f,r=1-u,ang=j*2.094f+u*5.6f-t*5;
    Vector3 p=src+V(Cos(ang)*r*1.48f,Sin(ang)*r*.95f,r*.41f);
    Line(p,p+V(Cos(ang),Sin(ang),0)*.094f,u,ice,charge*Sin(PI*u),i);
    Dot(p,.053f,cyan,charge*R());}}
  for(int i=0;i<240;i++){
   float u=Repeat(R()-t*1.32f,1),q=R()*6.28f+u*4;
   Dot(src+V(Cos(q)*1.8f,Sin(q)*1.14f,R()*.87f)*u,.02f+R()*.076f,ice,charge*Sin(u*PI));}
  Vector3 Center(float u)=>Vector3.Lerp(src,end,u)+V(.024f*Sin(24*u-27*t),.21f*Sin(PI*u),0);
  if(hi>lo){
   for(int j=0;j<18;j++){
    for(int i=0;i<=64;i++){
     float u=Lerp(lo,hi,i/64f),ph=u*13-t*26+j*2.4f,ang=j*2.4f+u*6-t*9+.15f*Sin(ph);
     float radius=(.11f+.13f*u)*(.92f+.12f*Sin(ph)+.09f*Sin(31*u-40*t+j))*(j<10?.66f:1.15f);
     Vector3 d=V(Cos(ang),Sin(ang),.37f*Sin(ang)),p=Center(u);
     Line(p+d*radius*(j<10?-.5f:.38f),p+d*radius,u,j<10?cyan:ice,j<10?.67f:.49f,i);
     if(j==0)Dot(p,.89f,cyan,.21f,1);}}
   for(int i=0;i<580;i++){
    float u=Repeat(R()+t*4.7f,1),q=R()*6.283f+u*3,r=(.07f+R()*.36f)*(.62f+u*.67f);
    if(u>lo&&u<hi)Dot(Center(u)+V(Cos(q)*r,Sin(q)*r,0),.02f+R()*.061f,ice,R());}}
  // Crown of arcing droplets around the impact.
  if(impact>0)for(int k=0;k<12;k++){
   float angle=k*PI/6+t*.54f;
   var dir=V(Cos(angle),0,Sin(angle));
   for(int i=0;i<12;i++){
    float f=Repeat(i/12f-t*1.9f,.999f);
    var drop=end+dir*(.13f+f*(.64f+.18f*(k%3)))+Vector3.up*(f*(1-f)*(2.6f+.45f*(k%4)));
    Dot(drop,.13f*(1-f)+.025f,ice,impact*(1-f));}}
  Dot(end,2.4f,cyan,impact,1);
  for(int j=0;j<3;j++){
   float f=Repeat(a-.15f+j*.19f,.6f),r=.17f+f*2.8f;
   for(int i=0;i<=80;i++){
    float q=i/80f*PI*2;var dir=V(Cos(q),0,Sin(q));var p=end+dir*(r+.028f*Sin(q*11+t*13));
    Line(p-dir*.16f,p+Vector3.up*.024f,i/80f,ice,impact*(1-f/.6f),i);}}
  for(int i=0;i<790;i++){
   float age=Repeat(R()+t,.55f),q=R()*6.283f,v=R()*3.1f+.8f,y=age*(1.5f+R()*3.64f-10*age);
   if(y>0)Dot(end+V(Cos(q)*age*v,y,Sin(q)*age*v),.024f+R()*.118f,Color.Lerp(cyan,ice,R()),impact*(1-age/.55f));}
  water.Clear();water.SetVertices(points);water.SetColors(colors);water.SetUVs(0,uv);water.SetTriangles(tris,0);
  for(int j=0;j<2;j++){spray[j].SetParticles(buf[j],num[j]);spray[j].Simulate(.001f,false,false,false);spray[j].Pause();}
 }
 public Animator animator;
 static readonly int Attack=Animator.StringToHash("Attack");

 public void PlayAttack(float distance)
 {
     if(!animator || !animator.isActiveAndEnabled) return;
     // Distance is in world units. The effect follows the local forward axis of the boss.
     reach=Max(1.6f,distance/Max(.001f,transform.TransformVector(Vector3.forward).magnitude));
     animator.SetTrigger(Attack);
 }
 void LateUpdate()
 {
     if(!animator || !animator.isActiveAndEnabled)
     {
         Clear();
         return;
     }
     var state=animator.GetCurrentAnimatorStateInfo(0);
     if(state.shortNameHash!=Attack && animator.IsInTransition(0))
         state=animator.GetNextAnimatorStateInfo(0);
     if(state.shortNameHash==Attack) Sample(state.normalizedTime*2.4f);
     else Clear();
 }
}
