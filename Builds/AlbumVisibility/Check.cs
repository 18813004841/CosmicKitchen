using System;
namespace CosmicKitchen {
 public sealed partial class RestaurantMainScene {
 public static void Main(){
 var s=new RestaurantMainScene();
 s.game=new Diner{viewFloor=1};s.Bind();s.OpenAlbum();
 if(s.PhotoCount!=30)throw new Exception("default");
 s.GiftPhotos=0;
 foreach(int stage in new[]{0,4,5,9,10,35,149,150}){
 s.game.tourCleared=stage;s.OpenAlbum();s.SelectPhoto(-1);
 int n=stage/5;
 s.SelectPhoto(n);
 if(s.PhotoCount!=n||s.photo!=-1)throw new Exception("access");
 s.Capture("Album"+stage+".png");
 if(n<30&&s.images.ContainsKey(PhotoKey(n,true)))throw new Exception("locked thumb");
 if(n>0){s.SelectPhoto(n-1);s.Capture("Last.png");s.Click(600,965);if(s.photo!=0)throw new Exception("wrap");s.AlbumBack();}
 if(stage==0){s.ClosePage();s.path=System.IO.Path.GetFullPath("test.json");s.EnterTour();s.tourMap=true;s.Capture("Map.png");if(s.images.ContainsKey(PhotoKey(0,true)))throw new Exception("map");s.ExitTour();s.OpenAlbum();}
 }
 Console.WriteLine("PASS");
 }
 }
}
