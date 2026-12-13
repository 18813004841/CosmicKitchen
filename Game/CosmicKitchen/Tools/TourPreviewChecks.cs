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
            foreach(int stage in new[]{5,21,43,65,85,101,1234}){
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
                Shot("Paid"+stage);
                height=1040;
            }
            game=new Diner{level=5,viewFloor=0,tourCleared=5,chefs=1,coins=10000};
            Bind();ExitTour();height=1280;
            Shot("Overview");Click(110,115);Assert(page==TourPage,"overview entry");
            StartTable();AdvanceTour(1);
            for(int i=0;i<900;i++)StepKitchen();
            Assert(game.completed>0&&table.counterSales>0,"restaurant running");
            ExitTour();EnterTour();Assert(tourPaused,"park");
            File.WriteAllText(Path.Combine(dir,"TourCheck.txt"),"PASS: first service, drag, carry, restore, pause, fail, retry, map, hints, chest, background sales, infinite stages");
        }
    }
}
