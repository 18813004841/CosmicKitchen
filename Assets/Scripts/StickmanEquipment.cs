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

    void LateUpdate()
    {
        if(!spine) return;
        var state=animator.GetCurrentAnimatorStateInfo(0);
        float stride=Mathf.Sin(state.normalizedTime*2*Mathf.PI);
        float speed=state.IsName("Run") ? 1 : state.IsName("Walk") ? .55f : 0;
        pace=Mathf.MoveTowards(pace,speed,Time.deltaTime*4);
        Pose(right,stride,pace);
        Pose(left,-stride,pace);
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

    void Pose(Grip hand,float stride,float speed)
    {
        const float length=.37335f;
        Quaternion hold=spine.rotation;
        if(!hand.free)
        {
            // Both archer grips share a single rigid frame so the string stays drawn.
            float swing=role==Role.Archer ? 0 : stride*(1.5f+speed*8);
            Quaternion frame=spine.rotation*Quaternion.Euler(swing,0,0);
            Vector3 target=spine.position+frame*(hand.offset*transform.lossyScale.x);
            Vector3 delta=target-hand.upper.position;
            float upper=Vector3.Distance(hand.upper.position,hand.lower.position);
            float lower=length*transform.lossyScale.x;
            float reach=Mathf.Clamp(delta.magnitude,Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
            Vector3 aim=delta.normalized;
            float along=(reach*reach+upper*upper-lower*lower)/(2*reach);
            Vector3 bend=Vector3.ProjectOnPlane(frame*hand.pole,aim).normalized;
            Vector3 elbow=aim*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            hand.upper.rotation=Quaternion.FromToRotation(hand.upper.up,elbow)*hand.upper.rotation;
            hand.lower.rotation=Quaternion.FromToRotation(hand.lower.up,aim*reach-elbow)*hand.lower.rotation;
            // Carry long weapons forward, clear of the ground during the contact phase.
            if(hand==right && (role==Role.Warrior || role==Role.Healer))
            {
                float angle=(role==Role.Warrior ? 30 : 26)+speed*12+stride*2;
                float height=transform.InverseTransformPoint(hand.lower.TransformPoint(0,length,0)).y;
                float minimum=Mathf.Acos(Mathf.Clamp01((height-.045f)/1.33f))*Mathf.Rad2Deg;
                angle=Mathf.Max(angle,minimum);
                hold=transform.rotation*Quaternion.Euler(-angle,0,6+speed*7);
            }
            else hold=frame;
        }
        hand.socket.SetPositionAndRotation(hand.lower.TransformPoint(0,length,0),hold);
    }
}

