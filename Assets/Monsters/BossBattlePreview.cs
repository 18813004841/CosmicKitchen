using UnityEngine;
using Sanctuary.City;
using Sanctuary.World;

// A non-destructive rehearsal using the expedition map, camera, formation and combat assets.
[RequireComponent(typeof(Camera))]
public sealed class BossBattlePreview : MonoBehaviour
{
    public GameObject[] bosses;
    public Material titanPaint;
    public int seed=7351;
    const float Cycle=8f;
    const float Scale=BattleAssets.CombatScale;
    static readonly Vector3[] Approach={
        new(-2.82f,0,6.04f),new(0,0,6.87f),new(2.82f,0,6.04f),
        new(-2.80f,0,-1.92f),new(2.80f,0,-1.92f),
        new(-2.59f,0,-6.78f),new(0,0,-6.75f),new(2.59f,0,-6.78f)
    };
    static readonly float[] Cue={2.15f,2.7f,2.15f,3.6f,3.25f,1.65f,4.15f,3.8f};
    static readonly float[] Reach={2.63f,3.08f,2.72f,1.86f,1.96f,4.68f,2.32f,4.49f};
    static readonly int[] Aim={0,1,2,0,2,0,1,2};
    readonly Fighter[] party=new Fighter[3], monsters=new Fighter[8];
    readonly Animator[] actors=new Animator[8];
    readonly bool[] fired=new bool[8];
    Camera view;
    BattleView art;
    Vector3 center;
    float time;

    static Vector3 Street(CityBattlefield city)
    {
        // Prefer the middle of an outdoor junction, away from the gate zoom.
        var best=city.StartPoint;
        int high=-1;
        foreach(var encounter in city.Encounters)
        {
            if(encounter.lotIndex>=0)continue;
            var point=encounter.position;
            if((point-city.StartPoint).magnitude<18 || Mathf.Abs(point.x)>city.Dimensions.x*.5f-7 ||
                Mathf.Abs(point.z)>city.Dimensions.y*.5f-10)continue;
            int score=0;
            foreach(var d in Approach)if(city.Clear(point,point+d))score+=500;
            for(int x=-5;x<=5;x++)for(int z=-7;z<=7;z++)
            {
                var q=point+new Vector3(x,0,z);
                if(city.Free(q)&&!city.Indoors(q))score++;
            }
            if(score>high){high=score;best=point;}
        }
        Debug.Log("City preview junction "+best+" score "+high);
        return best;
    }

    void Frame()
    {
        Expedition.FrameWorld(view,center-Vector3.up*.8f);
        view.orthographicSize*=.5f;
    }

    void Start()
    {
        view=GetComponent<Camera>();
        Frame();
        var city=new GameObject("City").AddComponent<CityBattlefield>();
        city.Build(view,seed,new Vector2(104,76));
        center=Street(city);
        Frame();
        city.Track(center);
        art=new GameObject("Combat").AddComponent<BattleView>();
        var assets=Resources.Load<BattleAssets>("BattleAssets");
        var data=BattleData.Load();
        for(int i=0;i<3;i++)
        {
            var hero=data.Get(1001+i).Copy();
            var body=assets.Spawn(hero,center+Vector3.right*((i-1)*1.55f*Scale),art.transform,Scale);
            body.rotation=Quaternion.identity;
            party[i]=new Fighter(hero,body,4);
            art.Register(party[i]);
        }
        for(int i=0;i<8;i++)
        {
            var go=Instantiate(bosses[i],center+Approach[i],Quaternion.LookRotation(-Approach[i]),art.transform);
            go.transform.localScale*=Scale;
            if(i==1)go.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial=titanPaint;
            actors[i]=go.GetComponentInChildren<Animator>();
            var unit=new UnitData{kind="Monster",model=bosses[i].name,hp=1000};
            monsters[i]=new Fighter(unit,go.transform,4);
            art.Register(monsters[i]);
        }
    }

    void LateUpdate()=>Frame();

    void Update()
    {
        time+=Time.deltaTime;
        if(time>=Cycle){time-=Cycle;System.Array.Clear(fired,0,8);}
        for(int i=0;i<8;i++)
        {
            var body=monsters[i].body;
            var target=party[Aim[i]].body;
            var start=center+Approach[i];
            var lane=Approach[i];
            if(i==0 || i==2)lane.z=3.15f;
            if(i==3 || i==4)lane.z=-.7f;
            if(i==5 || i==7)lane.z=-4.45f;
            var dir=(target.position-center-lane).normalized;
            var end=target.position-dir*Reach[i];
            float t=time-Cue[i];
            float retreat=Mathf.SmoothStep(0,1,(time-6.05f)/1.95f);
            float travel=Mathf.Clamp01(time/Cue[i])*(1-retreat);
            body.position=Vector3.Lerp(start,end,travel);
            float turn=Mathf.SmoothStep(0,1,(time-5.92f)/.32f)-Mathf.SmoothStep(0,1,(time-7.68f)/.32f);
            body.rotation=Quaternion.LookRotation((target.position-body.position).normalized)*Quaternion.Euler(0,turn*180,0);
            if(!fired[i] && t>=0)
            {
                fired[i]=true;
                if(body.TryGetComponent<SolarBeam>(out var light))light.PlayAttack(target.position+Vector3.up*BattleView.ProjectileHeight,target);
                else if(body.TryGetComponent<TorrentFX>(out var water))water.PlayAttack(Reach[i]);
                else if(body.TryGetComponent<GildedSlash>(out var bite))bite.PlayAttack(Reach[i]);
                else actors[i].SetTrigger("Attack");
                target.rotation=Quaternion.LookRotation(-dir);
                if(target.TryGetComponent<StickmanLocomotion>(out var move))move.PlayPunch();
            }
            art.Health(monsters[i],Time.deltaTime);
        }
    }
}

