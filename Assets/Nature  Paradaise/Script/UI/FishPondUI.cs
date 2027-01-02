using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-9500)]
public sealed class FishPondUI : MonoBehaviour
{
    public static FishPondUI Instance { get; private set; }
    public FishPond Pond { get; private set; }
    readonly List<int> bagSlots=new();
    readonly List<List<int>> groups=new();
    int bagSelection=-1,pondSelection=-1;
    bool bagFocused=true,dirty=true,released;
    float previousScale;
    public static void Show(FishPond pond)
    {
        if(pond==null||Instance!=null)return;
        var ui=new GameObject("Fish Pond UI",typeof(RectTransform)).AddComponent<FishPondUI>();
        Instance=ui;ui.Pond=pond;ui.previousScale=Time.timeScale;Time.timeScale=0;
        FishPondService.Changed+=ui.MarkDirty;pond.PlayerInventory.OnInventoryChanged+=ui.MarkDirty;
        ui.Build();ui.Refresh();
    }
    public static void Hide(FishPond pond){if(Instance!=null&&Instance.Pond==pond)Instance.Dispose();}
    void MarkDirty()=>dirty=true;
    void Update()
    {
        if(released)return;
        if(Pond==null||!Pond.isActiveAndEnabled||Pond.PlayerInventory==null){Dispose();return;}
        if(dirty)Refresh();
#if UNITY_EDITOR
        var focus=UnityEditor.EditorWindow.focusedWindow;if(focus==null||focus.GetType().Name!="GameView")return;
#else
        if(!Application.isFocused)return;
#endif
        if(GameplayInput.ConsumedThisFrame||GameplayPauseMenu.IsOpen)return;
        if(Input.GetKeyDown(KeyCode.Escape)){Pond.ClosePanel();return;}
        if(Input.GetKeyDown(KeyCode.A))Cycle(-1);if(Input.GetKeyDown(KeyCode.D))Cycle(1);
        if(Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.S)){SwitchSide();}
        if(Input.GetKeyDown(KeyCode.E))InsertSelected();if(Input.GetKeyDown(KeyCode.R))TakeSelected();if(Input.GetKeyDown(KeyCode.F))GiveFeed();if(Input.GetKeyDown(KeyCode.Tab))SwitchSide();if(Input.GetKeyDown(KeyCode.G))TakeReady();
    }
    public void Dispose()
    {
        if(released)return;released=true;if(Instance==this)Instance=null;
        FishPondService.Changed-=MarkDirty;if(Pond!=null&&Pond.PlayerInventory!=null)Pond.PlayerInventory.OnInventoryChanged-=MarkDirty;
        Time.timeScale=previousScale;Pond?.ClosePanel();GameplayInput.ConsumeCurrentFrame();gameObject.SetActive(false);Destroy(gameObject);
    }
    void OnDisable()=>Dispose();void OnDestroy()=>Dispose();
    public void SelectBag(int index){if(!bagSlots.Contains(index))return;bagSelection=index;bagFocused=true;MenuStage.Reveal(bagScroll,bagSlots.IndexOf(index),Across,Cell,Gap);RebuildCards();RenderDetail();}
    public void SelectPond(int index){if(index<0||index>=groups.Count)return;pondSelection=index;bagFocused=false;MenuStage.Reveal(pondScroll,index,Across,Cell,Gap);RebuildCards();RenderDetail();}
    void SwitchSide(){bagFocused=!bagFocused;RebuildCards();RenderDetail();GameplayInput.ConsumeCurrentFrame();}
    void Cycle(int direction)
    {
        if(bagFocused&&bagSlots.Count>0){int index=bagSlots.IndexOf(bagSelection);SelectBag(bagSlots[(index+direction+bagSlots.Count)%bagSlots.Count]);}
        else if(!bagFocused&&groups.Count>0)SelectPond((pondSelection+direction+groups.Count)%groups.Count);
    }
    public void InsertSelected(){if(bagSelection>=0)Pond.AddFish(bagSelection);Refresh();GameplayInput.ConsumeCurrentFrame();}
    public void TakeSelected(){if(pondSelection>=0&&pondSelection<groups.Count)Pond.TakeFish(groups[pondSelection][0]);Refresh();GameplayInput.ConsumeCurrentFrame();}
    public void TreatSelected(){if(pondSelection>=0&&pondSelection<groups.Count)Pond.TreatFish(groups[pondSelection][0]);Refresh();GameplayInput.ConsumeCurrentFrame();}
    public void GiveFeed()
    {
        for(int i=0;i<Pond.PlayerInventory.slots.Count;i++){var stack=Pond.PlayerInventory.GetSlot(i);if(Pond.IsFishFeed(stack)){var pond=Pond;if(!pond.TryFeedFromSlot(i)){Refresh();feedback.text=pond.Feedback;}GameplayInput.ConsumeCurrentFrame();return;}}
        feedback.text="Pakan ikan tidak tersedia di tas.";GameplayInput.ConsumeCurrentFrame();
    }
    public int TakeReady()
    {
        int moved=0;
        for(int i=Pond.Fish.Count-1;i>=0;i--)
        {
            var fish=Pond.Fish[i];if(!IsReady(fish))continue;int before=Pond.FishCount;Pond.TakeFish(i);if(Pond.FishCount<before)moved++;
        }
        Refresh();feedback.text=moved>0?$"{moved} ikan siap diambil.":"Belum ada ikan siap atau tas penuh.";GameplayInput.ConsumeCurrentFrame();return moved;
    }
    static ItemSO Item(FishPondFishData fish)=>fish==null?null:ItemCatalog.Resolve(fish.itemId,fish.assetName,fish.itemName);
    static FishSizeTier Tier(FishPondFishData fish)=>FishMeasurement.GetSizeTier(Item(fish),fish.sizeCm);
    static bool IsReady(FishPondFishData fish)=>fish!=null&&!fish.sick&&(Tier(fish)==FishSizeTier.Large||Tier(fish)==FishSizeTier.Jumbo);
    void Refresh()
    {
        dirty=false;bagSlots.Clear();groups.Clear();var inv=Pond.PlayerInventory;
        for(int i=0;i<inv.slots.Count;i++){var s=inv.GetSlot(i);if(s?.item!=null&&s.item.category==ItemCategory.Fish&&s.count>0)bagSlots.Add(i);}
        // Group only identical stored metadata so selection never hides differing growth or health.
        var keys=new Dictionary<string,int>();
        for(int i=0;i<Pond.Fish.Count;i++)
        {
            var f=Pond.Fish[i];string key=$"{f.itemId}|{f.assetName}|{f.sizeCm:R}|{f.weightKg:R}|{f.qualityStars}|{f.growthDays}|{f.daysWithoutFood}|{f.sick}";
            if(!keys.TryGetValue(key,out int row)){row=groups.Count;keys[key]=row;groups.Add(new List<int>());}groups[row].Add(i);
        }
        if(!bagSlots.Contains(bagSelection))bagSelection=bagSlots.Count>0?bagSlots[0]:-1;
        pondSelection=groups.Count>0?Mathf.Clamp(pondSelection,0,groups.Count-1):-1;
        int sick=Pond.Fish.Count(f=>f.sick);capacity.text=$"{Pond.FishCount} / {Pond.Capacity}"+(sick>0?$"   <color=#F27861>{sick} sakit</color>":"");bagCount.text=bagSlots.Count>0?$"{bagSlots.Count} jenis":"";
        int count=0;foreach(var s in inv.slots)if(Pond.IsFishFeed(s))count+=s.count;
        feedStatus.text=Pond.FeedStock>0?$"Pakan di kolam {Pond.FeedStock} / {Pond.FeedCapacity}   ·   di tas {count}":$"<color=#F27861>Pakan habis</color>   ·   di tas {count}";stock.Set(Pond.FeedCapacity>0?(float)Pond.FeedStock/Pond.FeedCapacity:0);
        feed.interactable=count>0&&Pond.FeedSpace>0;
        add.interactable=bagSelection>=0&&Pond.FishCount<Pond.Capacity;take.interactable=pondSelection>=0;ready.interactable=Pond.Fish.Any(IsReady);
        feedback.text=Pond.Feedback;RebuildCards();RenderDetail();
    }
    // ---------- The screen: the pond on the left, the fish in the bag beside it, the chosen one on the cream card ----------

    const int Across=5, Down=5;
    const float Cell=88f, Gap=12f, Side=Across*(Cell+Gap)-Gap, Left=30f, BagX=Left+Side+74f, CardX=BagX+Side+64f, Top=206f, CardW=420f, CardH=620f;
    readonly List<MenuStage.Tile> bagTiles=new(), pondTiles=new();
    readonly List<MenuStage.Meter> meters=new();
    RectTransform bagContent,pondContent,stars;
    ScrollRect bagScroll,pondScroll;
    TMP_Text capacity,bagCount,bagHead,pondHead,title,detail,growth,feedStatus,feedback,emptyBag,emptyPond;
    Image picture;
    MenuStage.Meter grown,stock;
    Button add,take,feed,ready,treat;

    void RebuildCards()
    {
        for(int i=0;i<Mathf.Max(bagSlots.Count,Across*Down);i++)
        {
            int n=i;if(bagTiles.Count<=i){var spot=MenuStage.Spot(i,Across,Cell,Gap);bagTiles.Add(MenuStage.MakeTile("Bag Fish "+i,bagContent,spot.x,spot.y,Cell,()=>{if(n<bagSlots.Count)SelectBag(bagSlots[n]);}));}
            var s=i<bagSlots.Count?Pond.PlayerInventory.GetSlot(bagSlots[i]):null;
            bagTiles[i].Paint(s?.item!=null?s.item.icon:null,s!=null&&s.count>1?s.count.ToString():"",s?.item!=null?s.item.itemName:"",bagFocused&&s!=null&&bagSlots[i]==bagSelection);
        }
        for(int i=0;i<bagTiles.Count;i++)bagTiles[i].rect.gameObject.SetActive(i<Mathf.Max(bagSlots.Count,Across*Down));
        for(int i=0;i<Mathf.Max(groups.Count,Across*Down);i++)
        {
            int n=i;if(pondTiles.Count<=i)
            {
                var spot=MenuStage.Spot(i,Across,Cell,Gap);var tile=MenuStage.MakeTile("Pond Fish "+i,pondContent,spot.x,spot.y,Cell,()=>SelectPond(n));pondTiles.Add(tile);
                meters.Add(MenuStage.MakeMeter(tile.rect,12,Cell-14,Cell-24,6,GameLook.Gold));
            }
            var f=i<groups.Count?Pond.Fish[groups[i][0]]:null;var item=Item(f);
            pondTiles[i].Paint(item!=null?item.icon:null,f!=null&&groups[i].Count>1?groups[i].Count.ToString():"",f!=null?item!=null?item.itemName:f.itemName:"",!bagFocused&&f!=null&&i==pondSelection);
            int needed=f!=null?FishPondService.GrowthDaysNeeded(Tier(f)):0;meters[i].root.gameObject.SetActive(f!=null);
            if(f!=null){meters[i].Set(needed==0?1:(float)f.growthDays/needed);meters[i].fill.GetComponent<Image>().color=f.sick?GameLook.Red:needed==0?GameLook.Good:GameLook.Gold;}
        }
        for(int i=0;i<pondTiles.Count;i++)pondTiles[i].rect.gameObject.SetActive(i<Mathf.Max(groups.Count,Across*Down));
        MenuStage.Tall(bagContent,Mathf.Max(bagSlots.Count,Across*Down),Across,Cell,Gap);MenuStage.Tall(pondContent,Mathf.Max(groups.Count,Across*Down),Across,Cell,Gap);
        emptyBag.gameObject.SetActive(bagSlots.Count==0);emptyPond.gameObject.SetActive(groups.Count==0);
        bagHead.color=bagFocused?Color.white:GameLook.Faint;pondHead.color=bagFocused?GameLook.Faint:Color.white;
    }
    static string SizeName(FishSizeTier tier)=>tier==FishSizeTier.Small?"Kecil":tier==FishSizeTier.Medium?"Sedang":tier==FishSizeTier.Large?"Besar":"Raksasa";
    void RenderDetail()
    {
        ItemSO item=null;float size=0,weight=0;int quality=0,count=0,days=0;bool sick=false;int hunger=0;
        if(bagFocused&&bagSelection>=0){var s=Pond.PlayerInventory.GetSlot(bagSelection);if(s?.item!=null){item=s.item;size=s.fishSizeCm;weight=s.fishWeightKg;quality=s.qualityStars;count=s.count;}}
        else if(!bagFocused&&pondSelection>=0&&pondSelection<groups.Count){var f=Pond.Fish[groups[pondSelection][0]];item=Item(f);size=f.sizeCm;weight=f.weightKg;quality=f.qualityStars;days=f.growthDays;count=groups[pondSelection].Count;sick=f.sick;hunger=f.daysWithoutFood;}
        MenuStage.Show(picture,MenuStage.Art(item));MenuStage.Stars(stars,count>0?quality:0,20,GameLook.Action);stars.anchoredPosition=new((CardW-5*21f)*.5f,stars.anchoredPosition.y);
        bool inPond=!bagFocused&&count>0;grown.root.gameObject.SetActive(inPond);growth.text="";
        if(count==0){title.text="Pilih ikan";detail.text=bagFocused?"Belum ada ikan di tas. Pancing dulu, lalu besarkan di sini.":"Kolam masih kosong.";}
        else
        {
            if(size<=0)size=FishMeasurement.FindDefinition(item)?.minimumSizeCm??15f;if(weight<=0)weight=FishMeasurement.EstimateWeightKg(item,size);
            var tier=FishMeasurement.GetSizeTier(item,size);int needed=FishPondService.GrowthDaysNeeded(tier);int remaining=tier==FishSizeTier.Small?FishPondService.SmallGrowthDays+FishPondService.MediumGrowthDays-days:tier==FishSizeTier.Medium?FishPondService.MediumGrowthDays-days:0;
            title.text=(item!=null?item.itemName:"Ikan")+(count>1?$" ×{count}":"");detail.text=$"{SizeName(tier)}   ·   {size:0.#} cm   ·   {weight:0.00} kg\n"+(bagFocused?"Besarkan di kolam supaya lebih mahal.":sick?$"Sakit, {hunger} hari tanpa pakan. Obati dulu.":needed==0?"Sudah besar, siap diambil.":$"{Mathf.Max(0,remaining)} hari lagi jadi besar.");
            if(inPond){grown.Set(needed==0?1:(float)days/needed);growth.text=needed==0?"Siap":$"{days} / {needed} hari";}
        }
        treat.gameObject.SetActive(!bagFocused&&sick);add.gameObject.SetActive(bagFocused);take.gameObject.SetActive(!bagFocused);
    }
    void Build()
    {
        var safe=MenuStage.Open(gameObject,465);var sheet=MenuStage.Sheet("Fish Pond",safe,CardX+CardW+Left,1000);
        capacity=MenuStage.Title(sheet,"Kolam ikan",null,MainMenuIcon.Kind.Fish,Left,46);
        pondHead=MenuStage.Words(sheet,"Di kolam",25,Left+2,Top-54,Side,38,Color.white);bagHead=MenuStage.Words(sheet,"Ikan di tas",25,BagX+2,Top-54,Side,38,Color.white);
        bagCount=MenuStage.Words(sheet,"",21,BagX+Side*.5f,Top-54,Side*.5f-2,38,GameLook.Faint,TextAlignmentOptions.MidlineRight);
        pondContent=MenuStage.Field("Pond",sheet,Left,Top,Across,Down,Cell,Gap,out pondScroll);bagContent=MenuStage.Field("Bag",sheet,BagX,Top,Across,Down,Cell,Gap,out bagScroll);
        emptyPond=MenuStage.Words(sheet,"Kolam masih kosong",23,Left,Top+200,Side,80,Color.white,TextAlignmentOptions.Center);emptyBag=MenuStage.Words(sheet,"Tidak ada ikan di tas",23,BagX,Top+200,Side,80,Color.white,TextAlignmentOptions.Center);
        // Feed: what is left in the pond and what the bag still holds.
        float low=Top+Down*(Cell+Gap)+18;
        feedStatus=MenuStage.Words(sheet,"",22,Left+2,low,Side,34,Color.white);stock=MenuStage.MakeMeter(sheet,Left,low+44,Side,12,GameLook.Good);
        feed=MenuStage.GlassPill(sheet,"Beri pakan","F",BagX,low,234,58,GiveFeed);ready=MenuStage.GlassPill(sheet,"Ambil yang siap","G",BagX+Side-244,low,244,58,()=>TakeReady());
        feedback=MenuStage.Words(sheet,"",22,Left,low+84,CardX+CardW-Left,36,GameLook.Orange);
        var card=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
        picture=MenuStage.Picture(card,(CardW-190)*.5f,22,190);title=MenuStage.Words(card,"",30,26,216,CardW-52,42,GameLook.Brown,TextAlignmentOptions.Center);
        stars=ConnectStyle.Px("Stars",card,0,264,0,20);detail=MenuStage.Words(card,"",19,28,296,CardW-56,100,GameLook.BrownSoft,TextAlignmentOptions.Top,true);
        grown=MenuStage.MakeMeter(card,34,414,CardW-68,14,GameLook.Action,true);growth=MenuStage.Words(card,"",19,30,434,CardW-60,30,GameLook.Brown,TextAlignmentOptions.Center);
        treat=MenuStage.Press(card,"Obati",null,30,468,CardW-60,56,false,TreatSelected);
        add=MenuStage.Press(card,"Masukkan","E",30,534,CardW-60,66,true,InsertSelected);take=MenuStage.Press(card,"Ambil","R",30,534,CardW-60,66,true,TakeSelected);
        MenuStage.Hints(safe,("A D","Pilih ikan",null),("W S","Ganti sisi",null),("Esc","Tutup",()=>Pond.ClosePanel()));
    }
}
