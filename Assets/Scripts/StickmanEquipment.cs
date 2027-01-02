using UnityEngine;

// Run after Animator and StickmanSkin.Ground. The skeleton ends at the forearm,
// so the two grips are virtual wrists at the forearm tips.
[DefaultExecutionOrder(100)]
public sealed class StickmanEquipment : MonoBehaviour
{
    public enum Role { Warrior, Mage, Healer, Archer, Warlock }
    public StickmanLocomotion Locomotion { get; private set; }
    Role role;
    Transform spine;
    float pace;
    float castStart = float.NegativeInfinity;
    Animator animator;
    SkinnedMeshRenderer body;
    MaterialPropertyBlock colors;
    Color eyes;
    Grip right, left;
    Transform rightHem,leftHem,rightKnee,leftKnee,backHem;

    sealed class Grip
    {
        public Transform upper, lower, socket;
        public Vector3 offset, pole;
        public bool free;
    }

    public void Equip(Role job, Mesh gear, Material material, Color eyeColor)
    {
        role=job;
        Locomotion=GetComponent<StickmanLocomotion>();
        if(TryGetComponent<RoundedHero>(out var hero))
        {
            hero.Equip(job);
            enabled=false;
            return;
        }
        animator=GetComponent<Animator>();
        body=GetComponentInChildren<SkinnedMeshRenderer>();
        eyes=eyeColor;
        if(GetComponent<StickmanSkin>().Skin==StickmanSkin.Style.Original)
            colors=new MaterialPropertyBlock();
        var bones=body.bones;
        Transform Bone(string name) => System.Array.Find(bones,b=>b.name==name);
        spine=Bone("Spine");
        var bind=gear.bindposes;
        Vector3 Anchor(int slot) => bind[slot].inverse.GetColumn(3);
        Grip Hand(string side,int slot,Vector3 pole,bool free)
        {
            var grip=new GameObject("Grip."+side).transform;
            grip.SetParent(transform,false);
            return new Grip {
                upper=Bone("Arm."+side), lower=Bone("Forearm."+side), socket=grip,
                offset=Anchor(slot)-Anchor(2), pole=pole, free=free
            };
        }
        float elbow=role==Role.Archer ? .22f : role==Role.Warrior ? -.4f : -1;
        right=Hand("R",4,new Vector3(1,elbow,0),role==Role.Mage);
        left=Hand("L",5,new Vector3(-1,-1,0),role==Role.Warrior);
        var outfit=new GameObject("Equipped "+job).AddComponent<SkinnedMeshRenderer>();
        outfit.transform.SetParent(transform,false);
        outfit.sharedMesh=gear;
        outfit.sharedMaterial=material;
        rightHem=new GameObject("Hem.R").transform;
        leftHem=new GameObject("Hem.L").transform;
        rightHem.SetParent(spine,false);
        leftHem.SetParent(spine,false);
        rightKnee=Bone("Shin.R");
        leftKnee=Bone("Shin.L");
        if(job==Role.Healer || job==Role.Warlock)
        {
            backHem=new GameObject("Hem.Back").transform;
            backHem.SetParent(spine,false);
        }
        outfit.bones=new[]{transform,Bone("Hips"),spine,Bone("Head"),right.socket,left.socket,
            rightHem,leftHem,backHem ? backHem : spine};
        outfit.quality=SkinQuality.Bone4;
        outfit.rootBone=transform;
        outfit.localBounds=new Bounds(Vector3.up*1.22f,new Vector3(2.4f,3.3f,3.4f));
        outfit.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        outfit.receiveShadows=false;
        outfit.skinnedMotionVectors=false;
    }

    public void Cast()
    {
        castStart=Time.time;
    }

    void LateUpdate()
    {
        if(!spine) return;
        var state=animator.GetCurrentAnimatorStateInfo(0);
        float stride=Mathf.Sin(state.normalizedTime*2*Mathf.PI);
        float speed=state.IsName("Run") ? 1 : state.IsName("Walk") ? .55f : 0;
        pace=Mathf.MoveTowards(pace,speed,Time.deltaTime*4);
        float elapsed=Time.time-castStart;
        Pose(right,stride,pace,elapsed);
        Pose(left,-stride,pace,elapsed);
        LiftHem(rightHem,rightKnee);
        LiftHem(leftHem,leftKnee);
        if(backHem)
            backHem.localRotation=Quaternion.Euler(pace*(4+3*stride*stride),0,0);
        if(colors!=null)
        {
            body.GetPropertyBlock(colors);
            colors.SetColor("_Eyes",eyes);
            body.SetPropertyBlock(colors);
        }
    }

    void LiftHem(Transform hem,Transform knee)
    {
        Vector3 leg=spine.InverseTransformPoint(knee.position);
        float lift=Mathf.Clamp(Mathf.Atan2(leg.z,-leg.y)*Mathf.Rad2Deg,0,70);
        hem.localRotation=Quaternion.Euler(-lift*.84f,0,0);
    }

    float CastPose(Grip hand,float elapsed,ref Vector3 target,ref Quaternion frame)
    {
        bool main=hand==right;
        float side=main?1:-1;
        bool support=role==Role.Healer || role==Role.Warlock;
        float windup=support ? .19f : .09f;
        float release=Mathf.SmoothStep(0,1,(elapsed-windup)/(support ? .2f : .105f));
        float weight=Mathf.SmoothStep(0,1,elapsed/windup)*
            (1-Mathf.SmoothStep(0,1,(elapsed-(support ? .46f : .24f))/(support ? .28f : .21f)));
        if(role==Role.Archer)
        {
            // The string and arrow are part of the bow mesh. Rotate about the nock
            // so both hands follow the same shaft until the drawing hand releases.
            var aim=transform.rotation*Quaternion.FromToRotation(left.offset-right.offset,Vector3.forward);
            float scale=transform.lossyScale.x;
            var nock=Vector3.Lerp(frame*(right.offset*scale),
                transform.TransformVector(new Vector3(.23f,.46f,-.22f)),weight);
            frame=Quaternion.Slerp(frame,aim,weight);
            target=spine.position+nock+frame*((hand.offset-right.offset)*scale);
            if(main)target+=transform.TransformVector(new Vector3(.11f,.04f,-.15f))*(release*weight);
            return weight;
        }

        Vector3 prepare,extend;
        if(role==Role.Mage)
        {
            // Lead with the orb, then thrust the free palm forward.
            prepare=main?new Vector3(.35f,-.18f,.12f):new Vector3(-.4f,.2f,.22f);
            extend=main?new Vector3(-.04f,.01f,.67f):new Vector3(-.32f,-.08f,.41f);
        }
        else if(role==Role.Healer)
        {
            prepare=main?new Vector3(.34f,.38f,.11f):new Vector3(-.24f,-.12f,.27f);
            extend=main?new Vector3(.32f,.18f,.41f):new Vector3(-.12f,.14f,.59f);
        }
        else
        {
            // Gather both hands at the chest, then open them above the shoulders.
            prepare=new Vector3(.08f*side,-.13f,.42f);
            extend=new Vector3(.4f*side,.43f,.27f);
        }
        var offset=Vector3.Lerp(prepare,extend,release);
        target=Vector3.Lerp(target,hand.upper.position+transform.TransformVector(offset),hand.free?1:weight);
        frame=Quaternion.Slerp(frame,transform.rotation,weight);
        return weight;
    }

    void Pose(Grip hand,float stride,float speed,float elapsed)
    {
        const float length=.37335f;
        Quaternion hold=spine.rotation;
        bool casting=role!=Role.Warrior && elapsed<(role==Role.Healer || role==Role.Warlock ? .74f : .45f);
        if(!hand.free || casting)
        {
            // Both archer grips share a single rigid frame so the string stays drawn.
            float swing=role==Role.Archer ? 0 : stride*(1.5f+speed*8);
            Quaternion frame=spine.rotation*Quaternion.Euler(swing,0,0);
            Vector3 target=spine.position+frame*(hand.offset*transform.lossyScale.x);
            float blend=casting?CastPose(hand,elapsed,ref target,ref frame):1;
            bool sword=hand==right && role==Role.Warrior;
            if(sword)
            {
                // Raise beside the head, cut forward, then blend back into the current stride.
                float raise=Mathf.SmoothStep(0,1,elapsed/.12f);
                float cut=Mathf.SmoothStep(0,1,(elapsed-.12f)/.13f);
                float recover=Mathf.SmoothStep(0,1,(elapsed-.27f)/.23f);
                float weight=raise*(1-recover);
                Vector3 reachTarget=Vector3.Lerp(new Vector3(.38f,.44f,.09f),
                    new Vector3(.14f,-.28f,.56f),cut);
                reachTarget.y+=.17f*Mathf.Sin(cut*Mathf.PI);
                target=Vector3.Lerp(target,hand.upper.position+transform.TransformVector(reachTarget),weight);
                // The mesh points down along the grip's local Y axis.
                float pitch=Mathf.Lerp(18+speed*12+stride*3,Mathf.Lerp(-42,118,cut),weight);
                hold=transform.rotation*Quaternion.Euler(pitch-180,0,10);
            }
            Vector3 delta=target-hand.upper.position;
            float upper=Vector3.Distance(hand.upper.position,hand.lower.position);
            float lower=length*transform.lossyScale.x;
            float reach=Mathf.Clamp(delta.magnitude,Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
            Vector3 aim=delta.normalized;
            float along=(reach*reach+upper*upper-lower*lower)/(2*reach);
            Vector3 bend=Vector3.ProjectOnPlane(frame*hand.pole,aim).normalized;
            Vector3 elbow=aim*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            void Aim(Transform bone,Vector3 direction)
            {
                var turn=Quaternion.FromToRotation(bone.up,direction);
                if(hand.free)turn=Quaternion.Slerp(Quaternion.identity,turn,blend);
                bone.rotation=turn*bone.rotation;
            }
            Aim(hand.upper,elbow);
            Aim(hand.lower,aim*reach-elbow);
            // Carry long weapons forward, clear of the ground during the contact phase.
            if(hand==right && role==Role.Healer)
            {
                float angle=26+speed*12+stride*2;
                float height=transform.InverseTransformPoint(hand.lower.TransformPoint(0,length,0)).y;
                float minimum=Mathf.Acos(Mathf.Clamp01((height-.045f)/1.33f))*Mathf.Rad2Deg;
                angle=Mathf.Max(angle,minimum);
                hold=transform.rotation*Quaternion.Euler(-angle,0,6+speed*7);
            }
            else if(!sword) hold=frame;
        }
        hand.socket.SetPositionAndRotation(hand.lower.TransformPoint(0,length,0),hold);
    }
}

