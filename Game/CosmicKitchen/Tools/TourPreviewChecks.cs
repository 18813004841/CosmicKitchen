using System;
using System.IO;
using System.Linq;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        void VerifyTour(string dir)
        {
            path=Path.Combine(dir,"tour-test.json");
            game=new Diner{viewFloor=1,spawn=999};
            Bind();
            void Assert(bool condition,string label){if(!condition)throw new Exception("Tour preview: "+label);}
            void Shot(string name)=>Capture(Path.Combine(dir,"Tour"+name+".png"));
            void Touch(int cell,bool first){
                var t=new TableLayout(height,table);
                Assert(TourPointer(t.X(cell,table.size),t.Y(cell,table.size),first),"finger "+cell);
            }
            game.Arrive();
            for(int i=0;i<90;i++)StepKitchen();
            Shot("Entrance");
            Click(510,115);
            Assert(page==AlbumPage&&PhotoCount==30&&game.tourCleared==0,"gift album");
            for(int i=0;i<PhotoCount;i++){
                SelectPhoto(i);
                Assert(Picture(PhotoKey(i)).Width==1536&&Picture(PhotoKey(i,true)).Width==384,"photo "+i);
            }
            AlbumBack();
            Shot("AlbumLast");Click(530,850);
            Assert(photo==29,"last thumbnail");
            Shot("PhotoLast");Click(605,965);
            Assert(photo==0&&albumSheet==0,"wrap to first");
            Shot("PhotoFirst");Click(360,965);
            Shot("Album");Click(560,1150);
            Assert(albumSheet==1&&photo<0,"next sheet");
            ClosePage();Shot("Home");
            Click(310,127);
            Assert(page==TourPage&&table.stage==1,"entrance");
            Shot("First");
            Touch(0,true);Touch(2,false);
            Assert(receipt!=null&&receipt.Won&&receipt.servedOpening&&game.coins==150,"fast stroke");
            AdvanceTour(1);
            Shot("FirstPaid");
            Click(510,1060);
            Assert(table.stage==2&&game.tourStreak==1,"continue");
            Touch(2,true);Touch(1,false);Touch(0,false);
            AdvanceTour(3);
            Assert(table.Count==1,"ready for carry");
            Shot("Carry");
            SuspendTour();
            float before=table.left;
            AdvanceTour(15);
            Assert(table.left==before,"suspend");
            Shot("Paused");
            game=Restore(File.ReadAllText(path));
            Bind();ResetTourView();page=0;EnterTour();
            Assert(tourPaused&&table.stage==2&&table.Count==1&&table.left==before,"saved timer");
            Shot("Restored");Click(360,680);
            Touch(3,true);Touch(6,false);
            Assert(receipt.Won&&table.longest==2&&game.tourCleared==2,"restored carry");
            AdvanceTour(1);
            Shot("Combo");
            int paid=game.coins;
            game=Restore(File.ReadAllText(path));Bind();
            Assert(game.tour==null&&game.coins==paid&&game.tourCleared==2,"saved payout");
            EnterTour();StartTable();AdvanceTour(65);
            Assert(!receipt.Won&&game.coins==paid&&game.tourStreak==0,"timeout");
            Shot("Lost");Click(469,850);
            Assert(receipt==null&&table.stage==3&&!table.started,"free retry");
            Shot("Retry");
            Click(610,110);Shot("Route");Click(360,1070);
            Assert(!tourMap&&!table.started,"map");
            height=1040;
            foreach(int stage in new[]{5,21,43,65,85,101,150,155,1234}){
                game=new Diner{level=35,viewFloor=1,tourCleared=stage-1,coins=20000,chefs=2};
                Bind();EnterTour();
                Shot("Short"+stage);
                VerifyNotch(Path.Combine(dir,"TourNotch"+stage+".png"));
                height=1430;
                Shot("Tall"+stage);
                for(int i=0;i<table.menu.Length;i++){
                    table.Clear();ClearHint();
                    var area=new TableLayout(height,table);
                    if(i==0)Click(TicketX(area,i),area.menuTop+40);
                    else TourHint(i);
                    Assert(hintRoute!=null,"order hint");
                    foreach(int tile in hintRoute)Touch(tile,true);
                    Assert(table.Done(i),"served ticket");
                    AdvanceTour(.6f);
                }
                Assert(receipt.Won&&table.longest==1,"independent win");
                if(table.World==3)Assert(!table.MetGoal&&receipt.ExtraXP==0,"hint costs only optional objective");
                if(stage%5==0&&stage<=150){
                    Assert(photo==stage/5-1,"postcard "+stage);
                    int balance=game.coins;
                    Assert(snapshotTime<ShutterAt,"focus after serving");
                    Shot("Focus"+stage);
                    Assert(!images.ContainsKey(PhotoKey(photo)),"photo hidden before shutter");
                    if(stage==5){
                        AdvanceTour(ShutterAt-snapshotTime+.02f);Shot("Flash");
                        Assert(!images.ContainsKey(PhotoKey(photo)),"blank print at flash");
                        AdvanceTour(.31f);Shot("Develop");
                        Assert(images.ContainsKey(PhotoKey(photo)),"print appears during development");
                        AdvanceTour(.88f);Shot("Stamp");
                        AdvanceTour(.6f);
                    }
                    else Click(360,710);
                    Assert(snapshotTime==SnapshotEnd&&game.coins==balance,"capture or skip without repeat payout");
                    Shot("CheckIn"+stage);Click(360,1040);
                    Assert(photo<0&&receipt.Won&&game.tourCleared==stage,"return to receipt");
                }
                else Assert(photo<0,"no extra postcard");
                Shot("Paid"+stage);
                if(stage==5){
                    Click(360,430);Assert(photo==0&&snapshotTime==SnapshotEnd,"reopen without capture");
                    ClosePage();Assert(photo<0&&page==TourPage,"back to payout");
                }
                height=1040;
            }
            game=new Diner{level=5,viewFloor=0,tourCleared=5,chefs=1,coins=10000};
            Bind();ExitTour();height=1280;
            Shot("OverviewHome");Click(305,115);Assert(page==AlbumPage,"overview album");
            height=1040;Shot("AlbumShort");ClosePage();height=1280;
            Shot("Overview");Click(110,115);Assert(page==TourPage,"overview entry");
            StartTable();AdvanceTour(1);
            for(int i=0;i<900;i++)StepKitchen();
            Assert(game.completed>0&&table.counterSales>0,"restaurant running");
            ExitTour();EnterTour();Assert(tourPaused,"park");
            ExitTour();
            game.staff.Add(new Server{floor=2});
            game.guests.Clear();
            // Enter the ice dining room from the ship at the reported 480 x 836 aspect.
            height=1254;focus=0;game.tourCleared=30;game.floorStyles[1]=3;
            Shot("WallIceOverview");Click(300,400);
            Assert(focus==2,"enter ice dining room");
            Shot("WallIceEntry");
            Click(238,201);
            Assert(page==0,"no photo on the lintel");
            Click(187,294);
            Assert(page==AlbumPage&&photo==0,"first ice photo on the glass");
            ClosePage();ClosePage();
            height=1280;game.floorStyles[1]=0;
            foreach(int stage in new[]{4,5,35,150}){
                game.tourCleared=stage;
                Shot("Wall"+stage);
                int stops=stage/5;
                Assert(VisitedStops==stops,"wall progress");
                Click(360,stage==4?488:324);
                Assert(page==0,stage==4?"no gift prints before first stop":"clear view between photos");
                if(stops>0){
                    if(stops==7)Click(187,282);
                    else Click(238,324);
                    Assert(page==AlbumPage&&photo==(stops==30?14:0),"open wall photo");
                    ClosePage();ClosePage();
                    Assert(page==0&&focus==2,"return to dining");
                }
            }
            for(int style=0;style<Diner.Styles.Length;style++){
                game.floorStyles[1]=style;
                focus=2;Shot("WallSkin"+style);
                focus=0;Shot("WallDeck"+style);
            }
            game.floorStyles[1]=0;
            focus=0;Shot("WallDeck");
            for(int i=0;i<4;i++)
                game.guests.Add(new Customer{id=i+1,level=2,floor=2,seat=i,skin=i,dish=i,phase=Phase.Calling,patience=Diner.CallTime,seatedFor=1,time=6});
            focus=2;Shot("WallBusy");
            focus=2;night=true;height=1040;game.floorStyles[1]=3;Shot("WallShort");
            height=1750;game.floorStyles[1]=1;Shot("WallTall");
            File.WriteAllText(Path.Combine(dir,"TourCheck.txt"),"PASS: first service, drag, carry, restore, pause, fail, retry, map, hints, chest, background sales, infinite stages");
        }
    }
}
