using UnityEngine;
public sealed class BossTrioPreview : MonoBehaviour {
 public Animator[] actors;
 float elapsed;
 Camera view;
 void Awake(){view=GetComponent<Camera>();}
 void Update(){
  view.orthographicSize=Mathf.Max(3.1f,3.1f/view.aspect);
  elapsed+=Time.deltaTime;
  if(elapsed<2.05f)return;
  elapsed=-1.7f;
  foreach(var a in actors)if(a)a.SetTrigger("Attack");
 }
}

