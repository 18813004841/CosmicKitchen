"""Prepare the isolated lossless game for function-level AssetBundles."""
import json, re, shutil, hashlib, sys
from pathlib import Path

here=Path(__file__).resolve().parent
tools=here.parent
root=tools.parent
work=root/'Builds/AsyncTrial'
if len(sys.argv)>1: work=work.with_name(f'AsyncTrial-{int(sys.argv[1]):03d}')
game=work/'Game'
assets=game/'Assets'
scripts=assets/'Scripts'
if game.resolve()!=game or not (work/'decoded.json').exists() or (game/'Temp/TuanjieLockfile').exists():
    raise RuntimeError("Expected closed lossless staging project")
if (game/'plan.json').exists():
    raise RuntimeError("Already staged")

groups={}
def add(name,phase,p):
    if not p.is_file(): raise FileNotFoundError(p)
    group=groups.setdefault(name,dict(key=name,phase=phase,paths=[]))
    assert phase==group['phase']
    group['paths'].append(p.relative_to(game).as_posix())

def classify(key,ext):
    if key.startswith('LocalAtlas/'): return 'building_'+key.split('/')[1].lower(),'home'
    if key.startswith('Stickmen/'): return 'hero_base','battle'
    if key in ('Battle','LootWeights'): return 'config_battle','home'
    if key=='BattleAssets': return 'battle_units','battle'
    if ext in ('.otf','.ttf'): return 'common_fonts','home'
    if ext=='.shader': return 'common_shaders','home'
    if ext=='.wav': return ('audio_skills','battle') if key.startswith('World/') else ('audio_ui','home')
    if ext=='.ogg': return ('music_home','home') if key.startswith('Home/') else ('music_battle','battle')
    if key.startswith('SkillArt/'): return 'skills','battle'
    if key.startswith('Formation/'): return ('formation_lineup' if key.endswith('Lineup') else 'formation_stage'),'battle'
    if re.fullmatch('World/Arena[0-6]',key): return 'arena_'+key[-1],'arena'+key[-1]
    mapping={
      'Home/TownComplete':('town_complete','town'),'Home/TownRuins':('town_ruins','town'),
      'Home/Workbench':('home_desk','home'),'Home/WorkbenchControls':('home_controls','home'),
      'Home/WorkshopLintel':('home_lintel','home'),'Home/Cards':('hero_cards','home'),
      'Home/FieldHUD':('battle_ui','battle'),'Home/FieldPack':('battle_ui','battle'),
      'Home/WorkshopSky':('window_sky','window'),'Home/HeroMasks':('gallery','gallery'),
      'Home/GalleryFrame':('gallery','gallery'),'Home/Sunset':('rewards','battle'),
      'Home/HarvestType':('rewards','battle'),'World/MonsterCore':('common_ui','home'),
      'World/EmberChest':('world_loot','world'),'World/ShelterDrops':('world_loot','world'),
      'World/SurveyPanel':('world_survey','world'),'World/ShelterVista':('card_vista','card'),
      'World/ShelterFrame':('card_props','card'),'World/ShelterProps':('card_props','card'),
      'World/MeadowGrass':('field_grass','battle')}
    if key in mapping: return mapping[key]
    if key in ['Home/Supplies','Home/Salvage','Home/FieldItems','Home/ElementCores','Home/Medkit']: return 'supplies','home'
    if key.startswith('Home/'): return 'common_ui','home'
    if key.startswith('World/'): return 'world_city','world'
    raise ValueError(key)

for part in ('Art','Configs'):
    src=assets/part/'Resources'
    dest=assets/part/'Packed'
    for file in sorted(src.rglob('*')):
        if not file.is_file() or file.suffix=='.meta' or file.name in ('ShelterLoading.bytes','WeChatBuildLabel.txt'): continue
        rel=file.relative_to(src)
        out=dest/rel
        out.parent.mkdir(parents=True,exist_ok=True)
        file.rename(out)
        meta=Path(str(file)+'.meta')
        if file.suffix=='.bytes':
            # Build-time TextAssets have no source meta. Keep their asset IDs stable across fresh exports.
            guid=hashlib.sha256(('PatternSanctuary/'+rel.as_posix()).encode()).hexdigest()[:32]
            Path(str(out)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\n')
        elif meta.exists(): meta.rename(Path(str(out)+'.meta'))
        if file.suffix!='.cginc': add(*classify(rel.with_suffix('').as_posix(),file.suffix),out)

add('home_scene','home',assets/'Scenes/ShelterHome.unity')
model=assets/'Art/StickmanV5'
add('hero_equipment','battle',model/'Equipment/Heroes.wardrobe')
for p in sorted(model.rglob('*')):
    if p.suffix in ('.anim','.controller','.fbx'): add('hero_animation','battle',p)
for p in sorted((assets/'Monsters').glob('*.prefab')): add('monsters','battle',p)
# Only roster prefabs, never the comparison meshes or preview assets.
roster=(scripts/'World/BossRoster.cs').read_text(encoding='utf8')
for model_name in re.findall(r'^\s*\("([a-zA-Z0-9]+)","',roster,re.M):
    prefab,=(assets/'Monsters').rglob(model_name+'.prefab')
    key='boss_'+model_name.lower()
    add(key,key,prefab)
for phase,keys in {
    'heroes':['hero_cards'],
    'tier2':['building_shelterindustry'],'tier3':['building_shelterorbit'],
    'legacy':['building_shelters'],'radio':['music_home'],'lineup':['formation_lineup'],
    'stage':['formation_stage'],'battleMusic':['music_battle'],
    'models':['battle_units','hero_base','hero_animation','hero_equipment','monsters'],
    'rewards':['rewards']
}.items():
    for key in keys: groups[key]['phase']=phase
number=int(sys.argv[1]) if len(sys.argv)>1 else 17
settings=(game/'ProjectSettings/ProjectSettings.asset').read_text(encoding='utf-8-sig')
version=re.search(r'^\s*bundleVersion:\s*(\d+\.\d+\.\d+)\s*$',settings,re.M)
if not version: raise ValueError('Expected a three-part Player version')
(game/'plan.json').write_text(json.dumps(dict(label=f'v{version[1]} (Build {number:03d})',files=list(groups.values())),indent=2))
with (assets/'csc.rsp').open('a') as f:f.write('\n-define:PS_BUNDLES\n')
for template,dest in [(here/'BundleBuild.cs.txt','Editor/BundleBuild.cs'),(here/'BundleGate.cs.txt','Scripts/BundleGate.cs'),(tools/'CdnArt.cs.txt','Scripts/CdnArt.cs')]:
    shutil.copyfile(template,assets/dest)

def patch(file,*edits):
    code=file.read_text(encoding='utf8')
    for old,new in edits:
        if code.count(old)!=1:raise ValueError((file,old))
        code=code.replace(old,new)
    file.write_text(code,encoding='utf8')

patch(assets/'Editor/WXExport.cs',
    ('var font = Sanctuary.World.Supplies.Font;', 'var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Packed/Home/GameUI.ttf");'),
    ('Assets/Configs/Resources/Battle.json','Assets/Configs/Packed/Battle.json'),
    ('if (!scenes.SequenceEqual(new[]{"Assets/Scenes/FirstScene.scene","Assets/Scenes/ShelterHome.unity"}))','if (scenes.First()!="Assets/Scenes/FirstScene.scene")'),
    ('string output = Environment','BundleBuild.Pack();\n        string output = Environment'))
patch(assets/'Editor/LocalScene.cs',
    ('LocalScene : IProcessSceneWithReport','LocalScene'),
    ('public void OnProcessScene(Scene scene, BuildReport report)','public static void Bake(Scene scene)'),
    ('if (scene.name!="ShelterHome" || report==null) return;','if(scene.name!="ShelterHome") throw new Exception("Expected home");'))
patch(scripts/'LocalAtlas.cs',
    ('void Awake()','''public static LocalAtlas Current;
    void OnDestroy(){if(Current==this)Current=null;}
    public void Bind(string phase)
    {
        var home=GetComponent<Sanctuary.Home.HomeScene>();
        for(int i=0;i<slices.Length;i++)
            if((i==15?"legacy":CdnArt.Tier(i+1))==phase && !home.shelters[i])
                home.shelters[i]=slices[i].Make();
        if(phase=="tier3" && home.Board!=null)home.BindEnergy();
    }
    void Awake()'''),
    ('for (int i=0; i<slices.Length; ++i) home.shelters[i]=slices[i].Make();','''Current=this;
        Bind("home");
        if(CdnArt.Has("building_shelterindustry"))Bind("tier2");
        if(CdnArt.Has("building_shelterorbit"))Bind("tier3");'''),
    ('0, SpriteMeshType.FullRect, border','0, vertices.Length>4 ? SpriteMeshType.Tight : SpriteMeshType.FullRect, border'),
    ('if (vertices != null && vertices.Length > 0) s.OverrideGeometry(vertices, triangles);',''))
patch(scripts/'ReleaseArt.cs',('var data = Resources.Load<TextAsset>(path);','''#if UNITY_EDITOR
        var data = Application.isPlaying || path == "ShelterLoading" ? Resources.Load<TextAsset>(path) :
            UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/Packed/"+path+".bytes");
#else
        var data = Resources.Load<TextAsset>(path);
#endif'''))
patch(scripts/'Startup/GameStartup.cs',
    ('var label = Resources.Load<TextAsset>("WeChatBuildLabel");','version = CdnArt.Label;'),
    ('version = label ? label.text.Trim() : "v" + Application.version;', 'yield return CdnArt.Boot();'),
    ('loading == null ? 0 : Mathf.Clamp01(loading.progress / .9f)','loading == null ? .9f*CdnArt.Progress : .9f+.1f*Mathf.Clamp01(loading.progress / .9f)'),
    ('DrawCover(screen);','''DrawCover(screen);
            if(CdnArt.Retry) GUI.Box(new Rect(screen.center.x-125, screen.center.y,250,44),"Tap to retry download");'''),
    ('bar.width *= loading == null ? .9f*CdnArt.Progress : .9f+.1f*Mathf.Clamp01(loading.progress / .9f);','''float progress=loading == null ? .9f*CdnArt.Progress : .9f+.1f*Mathf.Clamp01(loading.progress / .9f);
            bar.width*=progress;'''),
    ('GUI.Label(rect, version, versionStyle);\n            GUI.color = oldColor;', '''GUI.Label(rect, version, versionStyle);
            var percent=new GUIStyle(versionStyle){alignment=TextAnchor.MiddleCenter,fontSize=size+3};
            GUI.Label(new Rect(0,y-3*size,screen.width,3*size),Mathf.RoundToInt(progress*100)+"%",percent);
            GUI.color = oldColor;'''))
patch(scripts/'Home/HomeScene.cs',
    ('void Awake() { Initialize(); }','''public static int[] SavedLevels()
        {
            if(!PlayerPrefs.HasKey(SaveKey))return Array.Empty<int>();
            return JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey))?.levels ?? Array.Empty<int>();
        }
        void Awake() { Initialize(); }
        System.Collections.IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2f);
            if(Board!=null && gameObject.activeInHierarchy &&
                Application.internetReachability==NetworkReachability.ReachableViaLocalAreaNetwork)
                CdnArt.Prefetch("lineup","window","heroes");
        }'''),
    ('var shader=Resources.Load<Shader>("Home/ShelterEnergy");','''BindEnergy();
            InitializeBoard(start);
        }
        public void BindEnergy()
        {
            if(!shelters[12] || animated[0])return;
            var shader=Resources.Load<Shader>("Home/ShelterEnergy");'''),
    ('Board = new ShelterBoard(start);','''}
        void InitializeBoard(int[] start)
        {
            Board = new ShelterBoard(start);'''),
    ('int count = 0, level = Board.Level;', '''if(CdnArt.Delay(Refresh,CdnArt.Buildings(Board.Levels,true)))return;
            int count = 0, level = Board.Level;'''))
patch(scripts/'Home/RadioBuddy.cs',
    ('music.clip=Resources.Load<AudioClip>("Home/WorkshopRadio");',''),
    ('if(!Application.isPlaying || !listening || !music.clip || music.isPlaying)return;', '''if(!Application.isPlaying || !listening || music.isPlaying)return;
            if(!music.clip){
                if(!CdnArt.Has("music_home")){CdnArt.Prefetch("radio");return;}
                music.clip=Resources.Load<AudioClip>("Home/WorkshopRadio");
                if(!music.clip)return;
            }'''),
    ('age+=Time.unscaledDeltaTime;', '''if(listening && !music.clip && CdnArt.Has("music_home"))Resume();
            age+=Time.unscaledDeltaTime;'''))
patch(scripts/'Home/BackpackUI.cs',
    ('tab=section;', '''if(section==1 && CdnArt.Delay(()=>SwitchTab(section),CdnArt.Buildings(Inventory.shelters,true).Append("card").ToArray()))return;
            tab=section;'''))
patch(scripts/'Home/ShopUI.cs',
    ('ClearBag();\n            bag=WorkshopPanel("Shop"', '''if(section==2 && CdnArt.Delay(()=>DrawShop(section,offset,receipt),CdnArt.Buildings(Goods(section))))return;
            ClearBag();
            bag=WorkshopPanel("Shop"'''))
patch(scripts/'Home/HarvestView.cs',
    ('var bg=GraphicAt<Image>(home.hud.transform,"Harvest"', '''var phases=new List<string>(CdnArt.Buildings(bag.shelters)){"rewards"};
            if(bag.shelters.Count>0)phases.Add("card");
            if(CdnArt.Delay(()=>Show(home,bag,fallen,defeated,arenaResult),phases.ToArray()))return;
            var bg=GraphicAt<Image>(home.hud.transform,"Harvest"'''))
patch(scripts/'World/BattleAssets.cs',
    ('Instantiate(Array.Find(monsters,m=>m.name==u.model),point,rotation,parent)',
     'Instantiate(BossRoster.IsBoss(u)?CdnArt.BossPrefab(u.model):Array.Find(monsters,m=>m.name==u.model),point,rotation,parent)'))
patch(scripts/'World/WorldPopulation.cs',
    ('var bossRng=new System.Random(seed^0x39b71);','var bossRng=trip.BossRandom;'),
    ('var boss=trip.IsArena?null:BossRoster.Roll(data,trip.Level,bossRng);','var boss=trip.StageBoss;'),
    ('BossRoster.Create(data,trip.ArenaElement)','trip.StageBoss'))
patch(scripts/'World/Expedition.cs',
    ('int seed=System.Guid.NewGuid().GetHashCode()&int.MaxValue;', 'int seed=stageSeed;'),
    ('void Setup()','''int stageSeed;
        internal System.Random BossRandom;
        internal UnitData StageBoss;
        string[] stagePhases;
        void Setup()'''),
    ('data=BattleData.Load();','''data=BattleData.Load();
            stageSeed=System.Guid.NewGuid().GetHashCode()&int.MaxValue;
            BossRandom=new System.Random(stageSeed^0x39b71);
            StageBoss=IsArena?BossRoster.Create(data,ArenaElement):BossRoster.Roll(data,Level,BossRandom);
            stagePhases=StageBoss==null?new[]{"models","battle",MapPhase}:
                new[]{"models","battle",MapPhase,CdnArt.BossKey(StageBoss.model)};'''),
    ('trip.PlayBattleMusic();','''trip.StartCoroutine(trip.Preload());
        }
        string MapPhase=>IsArena?"arena"+ArenaElement:"world";
        System.Collections.IEnumerator Preload()
        {
            yield return null;
            var radio=home.GetComponent<RadioBuddy>();
            bool play=!radio || radio.Listening;
            if(play)CdnArt.Prefetch("battleMusic");
            CdnArt.Prefetch(stagePhases);
            if(!play)yield break;
            while(!CdnArt.Has("music_battle") && !CdnArt.Idle)yield return null;
            if(CdnArt.Has("music_battle"))PlayBattleMusic();'''),
    ('pavement.mainTexture = ReleaseArt.Load("World/MeadowGrass");',''),
    ('assets=Resources.Load<BattleAssets>("BattleAssets");',''),
    ('if(deployed)return;\n            if(!preview)', '''if(deployed)return;
            if(CdnArt.Delay(ToggleStage,"models","stage"))return;
            assets=Resources.Load<BattleAssets>("BattleAssets");
            if(!preview)'''),
    ('PlayerPrefs.SetString(FormationKey,', '''if(CdnArt.Delay(()=>Deploy(supplied),stagePhases))return;
            assets=Resources.Load<BattleAssets>("BattleAssets");
            pavement.mainTexture=ReleaseArt.Load("World/MeadowGrass");
            CdnArt.Prefetch("rewards");
            PlayerPrefs.SetString(FormationKey,'''),
    ('if(unloading!=null)unloading.completed+=_=>Resources.UnloadUnusedAssets();','CdnArt.ReleaseWorld();'))
for script,signature,call in [
    ('Home/TownUI','void OpenTown()', 'OpenTown,"town","heroes"'),
    ('Home/GalleryUI','void Open()', 'Open,"window","gallery","heroes"'),
    ('Home/ShopUI','void OpenShop()', 'OpenShop,"window","heroes"'),
    ('Home/BackpackUI','void OpenBag(int section)', '()=>OpenBag(section),"window","heroes"'),
    ('Home/ShelterCardView','public static void Show(HomeScene home,int level)', '()=>Show(home,level),"card",CdnArt.Tier(level)'),
    ('World/Expedition','static void Open(HomeScene source, int level,int element)', '()=>Open(source,level,element),"lineup","window","heroes",CdnArt.Tier(level)')]:
    anchor=signature+'\n        {'
    patch(scripts/(script+'.cs'),(anchor,anchor+'\n            if(CdnArt.Delay('+call+'))return;'))
(assets/'link.xml').write_text('''<linker>
  <assembly fullname="Assembly-CSharp" preserve="all"/>
  <assembly fullname="UnityEngine.UI" preserve="all"/>
  <assembly fullname="UnityEngine.AnimationModule"><type fullname="UnityEngine.Animator" preserve="all"/></assembly>
  <assembly fullname="UnityEngine.CoreModule"><type fullname="UnityEngine.SkinnedMeshRenderer" preserve="all"/></assembly>
</linker>''')
print(len(groups),'bundles planned')
