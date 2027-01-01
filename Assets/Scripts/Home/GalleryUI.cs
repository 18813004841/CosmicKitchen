using System;
using System.Collections.Generic;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.Home
{
    internal sealed partial class WarehouseUI
    {
        static readonly string[] Filters={"全部","已获得","未获得"};
        readonly List<UnitData> galleryHeroes=new List<UnitData>();
        readonly Dictionary<int,int> copies=new Dictionary<int,int>();
        readonly Button[] filters=new Button[Filters.Length];
        GalleryCard[] tiles;
        Action<int,float> resizeGallery;
        UnitData[] roster;
        RectTransform gallery,detail,progress;
        Text galleryEnergy,ownership,empty,skill;
        GalleryCard portrait;

        sealed class GalleryCard
        {
            public RawImage art,frame;
            public Image backing,badge,padlock;
            public Text name,amount;
            public UnitData unit;
        }

        void Open()
        {
            if(home.Board.Moving || home.Confirmation.IsOpen)return;
            catalog ??= BattleData.Load();
            Inventory.Prepare(catalog,home.extraHeroIds);
            if(!gallery)BuildGallery();
            copies.Clear();
            int acquired=0;
            foreach(var card in Inventory.cards)
            {
                copies.TryGetValue(card.id,out int count);
                copies[card.id]=count+1;
            }
            foreach(var hero in roster)if(copies.ContainsKey(hero.id))acquired++;
            galleryEnergy.text=Inventory.energy.ToString("N0");
            ownership.text=acquired+" / "+roster.Length;
            progress.sizeDelta=new Vector2(530f*acquired/roster.Length,16);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=false;
            gallery.SetAsLastSibling();
            gallery.gameObject.SetActive(true);
            FilterGallery(0);
        }

        void Close()
        {
            detail.gameObject.SetActive(false);
            gallery.gameObject.SetActive(false);
            home.sceneCamera.GetComponent<Physics2DRaycaster>().enabled=!town || !town.gameObject.activeSelf;
        }

        void BuildGallery()
        {
            var all=new List<UnitData>(Array.FindAll(catalog.units,u=>u.kind=="Hero"));
            for(int id=LootRules.RecruitStart;LootRules.Recruit(id);id++)
                all.Add(LootRules.Hero(catalog,id));
            roster=all.ToArray();
            gallery=WorkshopPanel("Hero gallery","英雄图鉴",Close,out galleryEnergy);
            for(int i=0;i<filters.Length;i++)
            {
                int index=i;
                filters[i]=MetalButton(gallery,"Filter "+i,Filters[i],(i-1)*302-4,609,292,122,
                    ()=>FilterGallery(index),size:38);
            }
            Label(gallery,"收集进度",-381,506,32,Parchment,Supplies.Font);
            Box(gallery,"Meter rim",0x887352,-9,506,540,26);
            var track=Box(gallery,"Meter",0x181510,-9,506,536,22);
            progress=Box(track.transform,"Progress",0xFFBF51,0,0,530,16).rectTransform;
            progress.pivot=new Vector2(0,.5f);
            progress.anchoredPosition=Vector2.left*265;
            ownership=Label(gallery,"",374,506,33,Cream);
            empty=Label(gallery,"",0,-120,40,Parchment,Supplies.Font);
            resizeGallery=BuildCardScroll(gallery,-196,out var grid);
            tiles=new GalleryCard[roster.Length];
            for(int i=0;i<tiles.Length;i++)
            {
                var tile=tiles[i]=CreateGalleryCard(grid,"Card "+i,(i%Columns-1)*302-8,-RowHeight*(i/Columns+.5f),1);
                tile.backing.rectTransform.anchorMin=tile.backing.rectTransform.anchorMax=
                    tile.art.rectTransform.anchorMin=tile.art.rectTransform.anchorMax=new Vector2(.5f,1);
                Click(tile.art,()=>ShowDetail(tile.unit));
            }

            var shade=Box(gallery,"Detail",0x120F0C,0,0,6000,6000);
            shade.sprite=null;
            shade.color=new Color(.055f,.043f,.034f,.95f);
            detail=shade.rectTransform;
            Click(shade,()=>detail.gameObject.SetActive(false));
            portrait=CreateGalleryCard(detail,"Portrait",0,160,2.8f);
            skill=Label(detail,"",0,-490,40,Cream,Supplies.Font);
            MetalButton(detail,"Dismiss","返回",0,-676,316,140,()=>detail.gameObject.SetActive(false),size:42);
            detail.gameObject.SetActive(false);
        }

        GalleryCard CreateGalleryCard(RectTransform parent,string name,float x,float y,float scale)
        {
            var tile=new GalleryCard();
            tile.backing=Box(parent,name+" backing",0x585450,x,y,250*scale,370*scale);
            var root=Node(parent,name,x,y,264,385);
            root.localScale=Vector3.one*scale;
            tile.art=root.gameObject.AddComponent<RawImage>();
            tile.art.raycastTarget=false;
            tile.frame=Node(root,"Frame",0,0,264,385).gameObject.AddComponent<RawImage>();
            tile.frame.texture=Resources.Load<Texture2D>("Home/GalleryFrame");
            tile.frame.color=ColorOf(0xB5B4B1);
            tile.frame.raycastTarget=false;
            tile.name=Label(root,"",0,-144,30,ColorOf(0xDFD6C5),Supplies.Font);
            tile.badge=Box(root,"Copies",0xA88A59,85,161,84,46);
            Box(tile.badge.transform,"Plate",0x170F09,0,0,80,42);
            tile.amount=Label(tile.badge.transform,"",0,0,29,Cream,Supplies.Font);
            tile.amount.rectTransform.sizeDelta=new Vector2(78,42);
            tile.amount.resizeTextForBestFit=true;
            tile.amount.resizeTextMinSize=15;
            tile.amount.resizeTextMaxSize=29;
            tile.padlock=Box(root,"Locked",0x211C17,87,150,52,52);
            Symbol(tile.padlock.transform,Resources.Load<Texture2D>("Home/Elements"),7,0,42);
            return tile;
        }

        void FilterGallery(int index)
        {
            for(int i=0;i<filters.Length;i++)
            {
                ((RawImage)filters[i].targetGraphic).uvRect=i==index?WorkbenchArt.Red:WorkbenchArt.Steel;
                filters[i].GetComponentInChildren<Text>().color=i==index?Cream:White;
            }
            galleryHeroes.Clear();
            foreach(var hero in roster)
                if(index==0 || copies.ContainsKey(hero.id)==(index==1))galleryHeroes.Add(hero);
            empty.text=galleryHeroes.Count>0?"":index==2?"已收集全部英雄":"暂无已获得英雄";
            resizeGallery(galleryHeroes.Count,0);
            for(int n=0;n<tiles.Length;n++)
            {
                var tile=tiles[n];
                tile.art.gameObject.SetActive(n<galleryHeroes.Count);
                if(n<galleryHeroes.Count)BindGallery(tile,galleryHeroes[n]);
                else tile.backing.enabled=false;
            }
        }

        void BindGallery(GalleryCard tile,UnitData unit)
        {
            tile.unit=unit;
            copies.TryGetValue(unit.id,out int count);
            bool owned=count>0;
            BindHero(tile.art,unit.id);
            if(!owned)tile.art.texture=Resources.Load<Texture2D>("Home/HeroMasks");
            tile.art.color=owned?Color.white:ColorOf(0x151519);
            tile.backing.enabled=tile.frame.enabled=tile.name.enabled=!owned;
            tile.name.text=unit.name;
            tile.padlock.gameObject.SetActive(!owned);
            tile.badge.gameObject.SetActive(owned);
            tile.amount.text="×"+count;
        }

        void ShowDetail(UnitData unit)
        {
            BindGallery(portrait,unit);
            skill.text=unit.element+"  ·  "+unit.role+"     /     "+unit.skill;
            detail.gameObject.SetActive(true);
        }
    }
}
