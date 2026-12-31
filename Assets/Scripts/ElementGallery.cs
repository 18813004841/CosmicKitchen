using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(Camera))]
public sealed class ElementGallery : MonoBehaviour
{
    public Transform[] groups;
    public GameObject motionPreview;
    Camera view;
    float aspect;
    int focus = -1;
    StickmanEquipment[,] dressed;
    int gait;
    const float Step = 1.76f, Row = 3.12f;

    static readonly Color[] OriginalEyes = {
        new Color(1,.25f,.09f), new Color(.28f,.62f,1), new Color(.39f,1,.68f),
        new Color(1,.72f,.18f), new Color(.8f,.3f,1)
    };

    void OnEnable()
    {
        view=GetComponent<Camera>();
        if (groups != null && groups.Length>0 && groups[0])
        {
            if(Application.isPlaying && dressed==null) CreateActors();
            Layout(Application.isPlaying ? view.aspect : 16f/9,-1);
        }
    }

    void CreateActors()
    {
        dressed=new StickmanEquipment[groups.Length,5];
        for(int i=0;i<groups.Length;i++)
        for(int j=0;j<5;j++)
        {
            Transform parent=groups[i].GetChild(j);
            var gear=parent.Find("Gear");
            var skin=StickmanModel.Spawn(StickmanType.Hero,parent.position,parent.rotation,parent,
                style:(StickmanSkin.Style)i);
            var actor=dressed[i,j]=skin.gameObject.AddComponent<StickmanEquipment>();
            actor.Equip((StickmanEquipment.Role)j,gear.GetComponent<MeshFilter>().sharedMesh,
                gear.GetComponent<MeshRenderer>().sharedMaterial,OriginalEyes[j]);
        }
        SetMotion(0);
    }

    public void SetMotion(int index)
    {
        gait=index;
        for(int i=0;i<groups.Length;i++)
        for(int j=0;j<5;j++)
        {
            var actor=dressed[i,j];
            foreach(Transform child in actor.transform.parent)
                child.gameObject.SetActive(child==actor.transform ? index>=0 : index<0);
            if(index<0) continue;
            actor.Locomotion.motion=(StickmanLocomotion.Motion)index;
        }
    }

    public void Layout(float ratio,int selected)
    {
        view=GetComponent<Camera>();
        aspect=ratio;
        focus=selected;
        bool single=focus>=0;
        int columns=single || ratio<1.13f ? 1 : 2;
        int rows=single ? 1 : (groups.Length+columns-1)/columns;
        int perRow=single && ratio<1.28f ? (ratio<.76f ? 2 : 3) : 5;
        int lines=(5+perRow-1)/perRow;
        float width=Step*perRow+.24f, height=Row*lines;
        view.orthographicSize=.51f*Mathf.Max(height*rows,width*columns/ratio);
        var block=new MaterialPropertyBlock();
        for(int i=0;i<groups.Length;i++)
        {
            Transform group=groups[i];
            group.gameObject.SetActive(!single || i==focus);
            float x=single ? 0 : (i%columns-(columns-1)*.5f)*width;
            float y=single ? 0 : ((rows-1)*.5f-i/columns)*height;
            group.position=transform.right*x+transform.up*y;
            for(int j=0;j<5;j++)
            {
                var actor=group.GetChild(j);
                int count=Mathf.Min(perRow,5-j/perRow*perRow);
                float dx=(j%perRow-(count-1)*.5f)*Step;
                float dy=((lines-1)*.5f-j/perRow)*Row-1.03f;
                actor.position=group.position+transform.right*dx+transform.up*dy;
                block.Clear();
                if(i==0) block.SetColor("_Eyes",OriginalEyes[j]);
                block.SetMatrix("_WorldToHero",actor.worldToLocalMatrix);
                block.SetVector("_Head",new Vector4(0,actor.GetChild(0).GetComponent<MeshFilter>().sharedMesh.bounds.max.y-.239f,0,0));
                block.SetFloat("_FireOffset",j*.36f);
                foreach(var r in actor.GetComponentsInChildren<MeshRenderer>(true))
                    if(r.transform.parent==actor && r.name!="Gear") r.SetPropertyBlock(block);
            }
            group.GetChild(5).position=group.position-transform.up*(height*.5f-.22f);
        }
    }

    void Update()
    {
        if(!Application.isPlaying || !motionPreview) return;
        if(Input.GetKeyDown(KeyCode.M))
        {
            bool show=motionPreview.activeSelf;
            motionPreview.SetActive(!show);
            view.enabled=show;
            if(show) Layout(view.aspect,focus);
            else foreach(var g in groups) g.gameObject.SetActive(false);
        }
        if(!view.enabled) return;
        if(gait>=0)
        {
            var facing=Quaternion.Euler(0,gait==0 ? -8 : -26,0);
            foreach(var actor in dressed)
                actor.transform.localRotation=Quaternion.RotateTowards(actor.transform.localRotation,
                    facing,Time.deltaTime*90);
        }
        if(Input.GetKeyDown(KeyCode.Alpha0)) SetMotion(-1);
        if(Input.GetKeyDown(KeyCode.Alpha1)) SetMotion(0);
        if(Input.GetKeyDown(KeyCode.Alpha2)) SetMotion(1);
        if(Input.GetKeyDown(KeyCode.Alpha3)) SetMotion(2);
        if(Input.GetKeyDown(KeyCode.Space)) SetMotion((gait+1)%3);
        if(!Mathf.Approximately(view.aspect,aspect)) Layout(view.aspect,focus);
        if(Input.GetKeyDown(KeyCode.Escape)) Layout(aspect,-1);
        else if(Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.S))
            Layout(aspect,(focus+1)%groups.Length);
        else if(Input.GetKeyDown(KeyCode.LeftArrow))
            Layout(aspect,focus<=0 ? groups.Length-1 : focus-1);
        else if(Input.GetMouseButtonDown(0))
        {
            if(focus>=0) { Layout(aspect,-1); return; }
            Vector2 point=Input.mousePosition;
            float scale=view.pixelHeight/(2*view.orthographicSize);
            for(int i=0;i<groups.Length;i++)
            {
                Vector2 offset=(point-(Vector2)view.WorldToScreenPoint(groups[i].position))/scale;
                if(Mathf.Abs(offset.x)<4.52f && Mathf.Abs(offset.y)<Row*.5f)
                { Layout(aspect,i); return; }
            }
        }
    }
}

