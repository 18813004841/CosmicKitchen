using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    // Preview coordinates are measured from the top-left of the 1080 x 1920 design.
    sealed class FormationStage
    {
        readonly Transform root;
        readonly Material backdrop;
        readonly Dictionary<int,Transform> actors = new Dictionary<int,Transform>();
        readonly Camera camera;
        // Render separated actors into one texture, then display only the central
        // strip of each cell. Wide hats, weapons and particles stay in their slot.
        readonly Camera portraits;
        readonly Material portraitBackground;
        readonly RenderTexture atlas;
        const float Height=902, Margin=250, Origin=100;

        public FormationStage(Transform root,Camera camera,Mesh displayMesh)
        {
            this.root=root;
            this.camera=camera;
            camera.transform.rotation=Quaternion.identity;
            root.rotation=camera.transform.rotation;
            var quad=new GameObject("Autumn",typeof(MeshFilter),typeof(MeshRenderer));
            quad.GetComponent<MeshFilter>().sharedMesh=displayMesh;
            quad.transform.SetParent(root,false);
            quad.transform.localPosition=Vector3.forward*5;
            quad.transform.localScale=new Vector3(21.6f,38.4f,1);
            backdrop=new Material(Resources.Load<Shader>("Formation/Stage"));
            backdrop.mainTexture=Resources.Load<Texture2D>("Formation/Autumn");
            quad.GetComponent<Renderer>().sharedMaterial=backdrop;
            portraits=new GameObject("Portrait camera").AddComponent<Camera>();
            portraits.transform.SetParent(root,false);
            portraits.transform.localPosition=new Vector3(Origin,0,-12);
            portraits.orthographic=true;
            portraits.orthographicSize=Height/400;
            portraits.clearFlags=CameraClearFlags.SolidColor;
            portraits.depth=camera.depth-1;
            atlas=new RenderTexture(2048,896,24){name="Lineup",filterMode=FilterMode.Bilinear};
            portraits.targetTexture=atlas;
            var background=Object.Instantiate(quad,root,false);
            background.transform.localPosition=new Vector3(Origin,0,5);
            portraitBackground=new Material(backdrop);
            background.GetComponent<Renderer>().sharedMaterial=portraitBackground;
        }

        public void Fit()
        {
            Rect area=GameViewport.SafeArea;
            if(area.width<=0 || area.height<=0)return;
            float scale=Mathf.Min(area.width/1080,area.height/1920);
            backdrop.SetFloat("_TopInset",Mathf.Max(0,(Screen.height-area.center.y)/scale-960));
            camera.orthographicSize=Screen.height/(400*scale);
            Vector2 offset=(area.center-new Vector2(Screen.width,Screen.height)*.5f)/(200*scale);
            var t=camera.transform;
            t.position=-t.forward*12-t.right*offset.x-t.up*offset.y;
        }

        public void Update(Expedition trip,BattleAssets assets,ExpeditionUI ui)
        {
            var keep=new HashSet<int>();
            int count=trip.Selection.Count;
            float spacing=1080f/Mathf.Max(1,count);
            float pitch=spacing+2*Margin;
            float width=pitch*Mathf.Max(1,count);
            portraits.enabled=count>0;
            portraits.aspect=width/Height;
            portraitBackground.SetVector("_Portrait",new Vector4(width,pitch,Margin,spacing));
            float scale=Mathf.Min(3.35f,2.63f+(5-count)*.22f);
            // Waist sits roughly 0.75 model units below the eyes.
            float eyeY=1074-150*scale;
            for(int i=0;i<Expedition.Limit;i++)
            {
                if(i>=trip.Selection.Count)
                {
                    ui.Slot(i,null,0,0,default);
                    continue;
                }
                var unit=trip.roster[trip.Selection[i]];
                keep.Add(unit.id);
                if(!actors.TryGetValue(unit.id,out var pivot))
                {
                    pivot=new GameObject(unit.name).transform;
                    pivot.SetParent(root,false);
                    var actor=assets.Spawn(unit,Vector3.zero,pivot);
                    actor.localRotation=Quaternion.Euler(0,180,0);
                    actor.GetComponent<StickmanLocomotion>().motion=StickmanLocomotion.Motion.Idle;
                    actors.Add(unit.id,pivot);
                }
                float x=(i-(count-1)*.5f)*spacing;
                pivot.localPosition=new Vector3(Origin+(i-(count-1)*.5f)*pitch/200,
                    (623-eyeY)/200f-1.68f*scale,0);
                pivot.localRotation=Quaternion.Euler(0,-x*.024f,0);
                pivot.localScale=Vector3.one*scale;
                ui.Slot(i,atlas,x,spacing,new Rect((i*pitch+Margin)/width,0,spacing/width,1));
            }
            foreach(int id in new List<int>(actors.Keys))
                if(!keep.Contains(id))
                {
                    trip.Art.Remove(actors[id].gameObject);
                    actors.Remove(id);
                }
            Fit();
        }

        public void Dispose()
        {
            if(portraits)portraits.targetTexture=null;
            atlas.Release();
            foreach(var asset in new Object[]{atlas,backdrop,portraitBackground})
                if(Application.isPlaying)Object.Destroy(asset);else Object.DestroyImmediate(asset);
        }
    }
}
