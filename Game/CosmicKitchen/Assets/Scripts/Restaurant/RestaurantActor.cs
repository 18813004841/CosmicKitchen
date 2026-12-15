using UnityEngine;
using UnityEngine.Rendering;

namespace CosmicKitchen
{
    // The simulation supplies the clip and phase. All limb transforms are native
    // AnimationClip bindings and can be previewed from the Animation window.
    [RequireComponent(typeof(Animation),typeof(SortingGroup))]
    public sealed class RestaurantActor : MonoBehaviour
    {
        public Transform[] bones;
        public Transform tray;
        public SpriteRenderer meal;
        public bool freezePose;
        [SerializeField] string action;
        [SerializeField] float phase;
        Animation player;
        SortingGroup group;
        AnimationClip clip;
        Vector3[] previous,scales;
        Quaternion[] rotations;
        float transition;
        Transform body,head,leftFoot,rightFoot;
        Vector3[] guestRest;
        SpriteRenderer face;
        void SetExpression(Sprite sprite)
        {
            if(!sprite){
                if(face)face.enabled=false;
                return;
            }
            if(!face){
                var art=head.Find("@head").GetComponent<SpriteRenderer>();
                face=new GameObject("Expression").AddComponent<SpriteRenderer>();
                face.transform.SetParent(art.transform,false);
                face.sortingOrder=art.sortingOrder+1;
                Vector3 a=art.sprite.bounds.size,b=sprite.bounds.size;
                face.transform.localScale=new Vector3(a.x/b.x,a.y/b.y,1);
            }
            face.sprite=sprite;
            face.enabled=true;
        }

        void Awake()
        {
            player=GetComponent<Animation>();
            player.enabled=false;
            group=GetComponent<SortingGroup>();
            foreach(var bone in bones)
            {
                if(bone.name=="body")body=bone;
                if(bone.name=="head")head=bone;
                if(bone.name=="foot0")leftFoot=bone;
                if(bone.name=="foot1")rightFoot=bone;
            }
            if(player.GetClip("Happy") && player.GetClip("Walk"))
                guestRest=System.Array.ConvertAll(bones,b=>b.localPosition);
            previous=new Vector3[bones.Length];
            rotations=new Quaternion[bones.Length];
            scales=new Vector3[bones.Length];
        }

        public void Apply(string next,float time,int order,Sprite food,Sprite expression=null)
        {
            group.sortingOrder=order;
            if(freezePose)return;
            SetExpression(expression);
            if(!clip || next!=action)
            {
                transition=clip?0:1;
                action=next;
                clip=player.GetClip(next);
                for(int i=0;i<bones.Length;i++)
                {
                    previous[i]=bones[i].localPosition;
                    rotations[i]=bones[i].localRotation;
                    scales[i]=bones[i].localScale;
                }
            }
            phase=Mathf.Clamp01(time);
            clip.SampleAnimation(gameObject,phase*clip.length);
            // SampleAnimation restores the rest transforms before each correction.
            if(next=="Walk" && guestRest!=null)
            {
                for(int i=1;i<bones.Length;i++)
                {
                    var bone=bones[i];
                    if(bone==head)continue;
                    float swing=RestaurantMainScene.GuestSwing;
                    float rotation=bone==body?RestaurantMainScene.GuestSway:swing;
                    bone.localRotation=Quaternion.Slerp(Quaternion.identity,bone.localRotation,rotation);
                    var p=bone.localPosition;
                    p.x=Mathf.Lerp(guestRest[i].x,p.x,swing);
                    if(bone==body)p.y=Mathf.Lerp(guestRest[i].y,p.y,rotation);
                    if(bone==leftFoot||bone==rightFoot)p.y+=RestaurantMainScene.GuestFootInset*.01f;
                    bone.localPosition=p;
                }
            }
            else if(next=="Walk" && body)body.localRotation*=Quaternion.Euler(0,0,-4);
            if(head && RestaurantMainScene.FacesTray(next))
            {
                head.localPosition+=Vector3.left*.04f;
                var scale=head.localScale;
                scale.x=-Mathf.Abs(scale.x);
                head.localScale=scale;
            }
            if(transition<1)
            {
                transition=Mathf.Min(1,transition+Time.deltaTime/.14f);
                float t=Mathf.SmoothStep(0,1,transition);
                for(int i=0;i<bones.Length;i++)
                {
                    Transform b=bones[i];
                    b.localPosition=Vector3.Lerp(previous[i],b.localPosition,t);
                    b.localRotation=Quaternion.Slerp(rotations[i],b.localRotation,t);
                    if(scales[i].x>0 && b.localScale.x>0)
                        b.localScale=Vector3.Lerp(scales[i],b.localScale,t);
                }
            }
            if(!tray)return;
            tray.rotation=Quaternion.identity;
            // The supporting wrist is still blending when the dish first appears.
            if(next=="Plate" || next=="Present"){
                var position=tray.position;
                position.x+=transform.position.x-meal.transform.position.x;
                tray.position=position;
            }
            meal.enabled=food;
            if(food)
            {
                meal.sprite=food;
                var bounds=food.bounds.size;
                float s=Mathf.Min(.6f/bounds.x,.44f/bounds.y);
                meal.transform.localScale=new Vector3(s,s,1);
            }
        }
    }
}
