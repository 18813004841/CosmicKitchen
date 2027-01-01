using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    // The same XZ footprint drives movement and the proximity overlay.
    public sealed partial class MeadowScenery : MonoBehaviour
    {
        Mesh mesh;
        Material material;
        readonly List<Vector3> circles = new List<Vector3>(); // x, z, blocking radius
        readonly Vector4[] heroes = new Vector4[Expedition.Limit];
        static readonly int PartyId = Shader.PropertyToID("_Party");
        public IReadOnlyList<Vector3> Circles => circles;
        public int Level { get; private set; }

        internal void ReserveEntrance()
        {
            for(int i=-1;i<=1;i++)
            {
                var p=ShelterGate.Rotation*Vector3.right*(i*.99f);
                circles.Add(new Vector3(p.x,ShelterGate.Offset+p.z,1.64f));
            }
        }

        public void Build(int level)
        {
            Level=level;
            mesh = new Mesh { name = "World scenery " + level };
            new Builder(level).Fill(mesh,circles);
            material = new Material(Resources.Load<Shader>("World/Scenery"));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void ShowNearby(List<Fighter> party)
        {
            for(int i=0;i<heroes.Length;i++)
            {
                var p=i<party.Count ? party[i].Pos : new Vector3(500,0,500);
                heroes[i]=new Vector4(p.x,p.z,0,0);
            }
            material.SetVectorArray(PartyId,heroes);
        }

        // Sweep each living member along the same displacement. Resolve the earliest
        // contact first, then sweep the remaining tangent against nearby obstacles.
        public Vector3 Move(Vector3 start, Vector3 delta, List<Fighter> party=null, Vector2 bounds=default)
        {
            Vector3 pos=start;
            for(int pass=0;pass<4 && delta.sqrMagnitude>1e-10f;pass++)
            {
                if(party!=null)
                {
                    delta.x=Mathf.Clamp(pos.x+delta.x,-bounds.x,bounds.x)-pos.x;
                    delta.z=Mathf.Clamp(pos.z+delta.z,-bounds.y,bounds.y)-pos.z;
                }
                float length=delta.magnitude;
                if(length<.00001f) break;
                var dir=delta/length;
                float first=length;
                Vector3 normal=Vector3.zero;
                for(int i=0;i<(party==null ? 1 : party.Count);i++)
                {
                    var from=party==null ? pos : party[i].Pos+(pos-start);
                    foreach(var c in circles)
                    {
                        float x=from.x-c.x, z=from.z-c.y;
                        if(Mathf.Abs(x)>first+c.z || Mathf.Abs(z)>first+c.z) continue;
                        float toward=-(x*dir.x+z*dir.z);
                        if(toward<=0) continue;
                        float cross=x*dir.z-z*dir.x;
                        float disc=c.z*c.z-cross*cross;
                        if(disc<=0) continue;
                        float hit=Mathf.Max(0,toward-Mathf.Sqrt(disc));
                        if(hit>=first) continue;
                        first=hit;
                        normal=(new Vector3(x,0,z)+dir*hit).normalized;
                    }
                }
                if(first>=length) return pos+delta;
                pos+=dir*Mathf.Max(0,first-.001f);
                var slide=dir-normal*Vector3.Dot(dir,normal);
                if(party==null)
                {
                    // Give a head-on pursuer a consistent way around the trunk.
                    if(slide.sqrMagnitude<.0001f) slide=new Vector3(-normal.z,0,normal.x);
                    slide.Normalize();
                }
                delta=slide*(length-first);
            }
            return pos;
        }

        void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(mesh); Destroy(material); }
            else { DestroyImmediate(mesh); DestroyImmediate(material); }
        }

        sealed partial class Builder
        {
            readonly int level;
            public Builder(int level) { this.level=level; }
            // Independent of the battle RNG.
            readonly System.Random rng = new System.Random(System.Guid.NewGuid().GetHashCode());
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Color32> colors = new List<Color32>();
            readonly List<int> indices = new List<int>();
            readonly List<Vector4> footprints = new List<Vector4>();
            readonly Vector3[] rim = new Vector3[7];
            readonly Vector3[] shoulder = new Vector3[7];
            float Range(float a, float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());
            static Color Tint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

            public void Fill(Mesh target,List<Vector3> circles)
            {
                var sites = new List<Vector3>();
                float x = Expedition.Width/2-2.5f, z = Expedition.Depth/2-2.5f;
                // Reserve two landmarks beside the spawn area, then scatter the rest.
                if(level>1)
                {
                    sites.Add(new Vector3(Range(4,5.6f),0,Range(7,9)));
                    sites.Add(new Vector3(Range(-6,-4),0,Range(-9,-7)));
                }
                int limit=level==1 ? 150 : 120;
                for (int attempt=0; attempt<900 && sites.Count<limit; attempt++)
                {
                    var p = new Vector3(Range(-x,x),0,Range(-z,z));
                    if (p.sqrMagnitude<49 || (p-Vector3.forward*ShelterGate.Offset).sqrMagnitude<16 ||
                        sites.Exists(other => (other-p).sqrMagnitude<16)) continue;
                    sites.Add(p);
                }
                // Paint from far to near so transparent shadows and foliage layer correctly.
                var first=sites[0];
                var second=sites[1];
                sites.Sort((a,b) => b.z.CompareTo(a.z));
                foreach (var p in sites)
                {
                    var circle=level==1 ? Cluster(p) : RegionalCluster(p,p==first ? .02f : p==second ? .41f : Range(0,1));
                    circles.Add(circle);
                    while(footprints.Count<vertices.Count) footprints.Add(circle);
                }
                // Draw after the props, still behind the fighters.
                foreach(var c in circles)
                {
                    int n=vertices.Count;
                    for(int i=0;i<4;i++)
                    {
                        vertices.Add(new Vector3(c.x+((i&1)==0?-1:1)*(c.z+.1f),.02f,
                            c.y+(i<2?-1:1)*(c.z+.1f)));
                        colors.Add(Color.clear);
                        footprints.Add(new Vector4(c.x,c.y,c.z,1));
                    }
                    indices.Add(n);indices.Add(n+2);indices.Add(n+1);
                    indices.Add(n+1);indices.Add(n+2);indices.Add(n+3);
                }
                if(vertices.Count>65535) target.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                target.SetVertices(vertices);
                target.SetUVs(0,footprints);
                target.SetColors(colors);
                target.SetTriangles(indices,0);
                target.UploadMeshData(true);
            }

            Vector3 Cluster(Vector3 p)
            {
                float size = Range(.68f,1.12f);
                float kind = Range(0,1);
                bool tree = kind<.32f;
                bool bush = kind>=.32f && kind<.55f;
                var green = Tint(rng.Next(5)==0 ? 0xA09349 : rng.Next(2)==0 ? 0x547D50 : 0x749246);
                var stone = Tint(rng.Next(2)==0 ? 0x888881 : 0x787F7B);
                Shadow(p,size*(tree ? 1.05f : .78f));
                if (tree)
                {
                    Facet(p,.19f*size,2.08f*size,Tint(0x855337),.82f);
                    if (rng.Next(2)==0)
                    {
                        for (int i=0;i<3;i++)
                            Facet(p+Vector3.up*((1.52f+.55f*i)*size),(.82f-.16f*i)*size,
                                1.28f*size,green*(.81f+.14f*i),.39f);
                    }
                    else
                    {
                        Facet(p+Vector3.up*(1.54f*size),.86f*size,1.56f*size,green,.98f);
                        Facet(p+new Vector3(-.51f,1.41f,-.18f)*size,.56f*size,1.08f*size,green*.94f,.86f);
                        Facet(p+new Vector3(.37f,1.62f,-.31f)*size,.53f*size,1.14f*size,green*1.13f,.89f);
                    }
                }
                else Facet(p,.72f*size,Range(.62f,1.1f)*size,bush?green:stone,.81f);

                int count = rng.Next(0,4);
                var center=p;
                float radius=(tree ? .35f : .73f)*size;
                float side = rng.Next(2)==0 ? -1 : 1;
                for (int i=0;i<count;i++)
                {
                    var at = p+new Vector3(side*Range(.56f,.91f),0,Range(-1.05f,-.12f))*size;
                    float r = Range(.2f,.43f)*size;
                    var offset=at-center;
                    float extra=offset.magnitude+r-radius;
                    if(extra>0)
                    {
                        center+=offset.normalized*(extra*.5f);
                        radius+=extra*.5f;
                    }
                    Shadow(at,r);
                    Facet(at,r,r*Range(.85f,1.6f),bush || (tree && i==0) ? green : stone,.76f);
                    side = -side;
                }
                return new Vector3(center.x,center.z,radius+.24f);
            }

            void Shadow(Vector3 p,float r)
            {
                p += new Vector3(.23f*r,.012f,-.12f*r);
                int center=vertices.Count;
                Color32 shade=new Color(.09f,.15f,.12f,.32f);
                vertices.Add(p);
                colors.Add(shade);
                for (int i=0;i<10;i++)
                {
                    float a=i*Mathf.PI/5;
                    vertices.Add(p+new Vector3(Mathf.Cos(a)*1.25f,0,Mathf.Sin(a))*r);
                    colors.Add(shade);
                    indices.Add(center);
                    indices.Add(center+1+(i+1)%10);
                    indices.Add(center+1+i);
                }
            }

            // Irregular bevelled forms with baked light on each face.
            void Facet(Vector3 p,float r,float h,Color tint,float taper)
            {
                float angle=Range(0,6.28f);
                var top=p+new Vector3(Range(-.18f,.18f)*r,h,0);
                for(int i=0;i<rim.Length;i++)
                {
                    float a=angle+i*(2*Mathf.PI/rim.Length);
                    var offset=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r*Range(.86f,1.09f);
                    rim[i]=p+offset;
                    shoulder[i]=p+offset*taper+Vector3.up*h*Range(.48f,.72f);
                }
                for(int i=0;i<rim.Length;i++)
                {
                    int j=(i+1)%rim.Length;
                    Face(rim[i],shoulder[i],rim[j],tint*.86f);
                    Face(rim[j],shoulder[i],shoulder[j],tint*.9f);
                    Face(shoulder[i],top,shoulder[j],tint);
                }
            }

            void Face(Vector3 a,Vector3 b,Vector3 c,Color tint)
            {
                var normal=Vector3.Cross(b-a,c-a).normalized;
                var color=tint*(.72f+.53f*Mathf.Max(0,Vector3.Dot(normal,new Vector3(-.48f,.84f,.25f))));
                color.a=1;
                Triangle(a,b,c,color);
            }

            void Triangle(Vector3 a,Vector3 b,Vector3 c,Color32 color)
            {
                int n=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            }
        }
    }
}
