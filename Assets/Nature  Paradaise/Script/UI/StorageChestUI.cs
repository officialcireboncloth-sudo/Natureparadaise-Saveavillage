using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-9500)]
public sealed partial class StorageChestUI : MonoBehaviour
{
    public static StorageChestUI Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    public ToolStorageChest Chest { get; private set; }
    public Refrigerator Fridge { get; private set; }
    public HouseStorageChest HouseChest { get; private set; }
    public ShippingBin Bin { get; private set; }
    GameObject confirmationPanel;
    TMP_Text confirmationText,shippingTotal;
    GameObject dragGhost;
    bool dragStorage;
    int dragIndex = -1;
    ItemStack dragStack;
    int StoredCount => Bin != null ? Bin.Listings.Count : Chest != null ? ToolStorageService.Entries.Count : Fridge != null ? RefrigeratorService.Entries.Count : HouseStorageService.Entries.Count;
    int StorageCapacity => Bin != null ? Mathf.Max(12,StoredCount) : Chest != null ? Mathf.Max(12,StoredCount) : Fridge != null ? RefrigeratorService.MaxSlots : HouseStorageService.Capacity;
    bool Accepts(ItemSO item) => item != null && (Bin != null ? item.CanSellAtMarket : Chest != null ? item.CanStoreInToolStorage : Fridge != null ? item.CanStoreInRefrigerator : HouseStorageService.Accepts(item));
    ItemStack Stored(int index)
    {
        if(index < 0 || index >= StoredCount) return null;
        if(Bin != null){var e=Bin.Listings[index];return new ItemStack{item=e.item,count=e.count,qualityStars=e.qualityStars,fishSizeCm=e.fishSizeCm};}
        if(Chest != null){var e=ToolStorageService.Entries[index];return new ItemStack{item=e.item,count=e.count};}
        if(Fridge != null){var e=RefrigeratorService.Entries[index];return new ItemStack{item=e.item,count=e.count,qualityStars=e.qualityStars,fishSizeCm=e.fishSizeCm,fishWeightKg=e.fishWeightKg};}
        return HouseStorageService.Entries[index];
    }
    bool MoveStack(bool take,int index,int count)
    {
        if(Bin!=null){if(take)return Bin.TryWithdraw(index,count);int before=Bin.PendingItemCount;Bin.RequestDeposit(index,count);return Bin.AwaitingConfirmation||Bin.PendingItemCount>before;}
        if(Chest!=null)return take?Chest.TryTake(index,count):Chest.TryStoreFromSlot(index,count);
        if(Fridge!=null)return take?Fridge.TryTake(index,count):Fridge.TryStore(index,count);
        return HouseChest!=null && (take?HouseChest.TryTake(index,count):HouseChest.TryStore(index,count));
    }
    string Feedback => Bin != null ? Bin.Feedback : Chest != null ? Chest.Feedback : Fridge != null ? Fridge.Feedback : HouseChest.Feedback;
    Inventory inventory;
    PlayerController movement;
    TimeManager clock;
    float previousScale;
    bool released, dirty, storageSelected;
    int bagIndex, chestIndex, quantity=1;
    RectTransform bagContent,chestContent,stars;
    ScrollRect bagScroll,chestScroll;
    TMP_Text bagCount,chestCount,bagHead,chestHead,kindText,title,detail,counts,price,amount,feedback;
    Image illustration;
    Button storeButton,takeButton;
    readonly List<MenuStage.Tile> bagTiles=new(), chestTiles=new();
    public static void Show(ToolStorageChest chest) => Open(chest?.PlayerInventory,chest,null,null);
    public static void Show(Refrigerator fridge) => Open(fridge?.PlayerInventory,null,fridge,null);
    public static void Show(HouseStorageChest chest) => Open(chest?.PlayerInventory,null,null,chest);
    public static void Show(ShippingBin bin) => Open(bin?.PlayerInventory,null,null,null,bin);
    static void Open(Inventory bag,ToolStorageChest tools,Refrigerator fridge,HouseStorageChest house,ShippingBin bin=null)
    {
        if(bag==null || IsOpen || BedRestMenu.IsOpen || AnimalCarePanel.IsOpen || WorldInteractionPrompt.IsSuppressed) return;
        var ui=new GameObject("House Storage UI",typeof(RectTransform)).AddComponent<StorageChestUI>();
        Instance=ui;ui.Chest=tools;ui.Fridge=fridge;ui.HouseChest=house;ui.Bin=bin;ui.inventory=bag;
        ui.movement=bag.GetComponent<PlayerController>();ui.clock=TimeManager.Instance;
        ui.previousScale=Time.timeScale;Time.timeScale=0;ui.movement?.AcquireMovementLock(ui);ui.clock?.AcquirePause(ui);
        WorldInteractionPrompt.AcquireSuppression(ui);GameplayInput.ConsumeCurrentFrame();
        bag.OnInventoryChanged+=ui.MarkDirty;ToolStorageService.Changed+=ui.MarkDirty;RefrigeratorService.Changed+=ui.MarkDirty;HouseStorageService.Changed+=ui.MarkDirty;
        ui.Build();ui.dirty=true;
    }
    void MarkDirty()=>dirty=true;
    void Update()
    {
        if(released)return;
        if((Chest==null && Fridge==null && HouseChest==null && Bin==null) || (Bin!=null&&!Bin.isActiveAndEnabled) || inventory==null){Close();return;}
#if UNITY_EDITOR
        var focus=UnityEditor.EditorWindow.focusedWindow;if(focus==null || focus.GetType().Name!="GameView")return;
#else
        if(!Application.isFocused)return;
#endif
        if(GameplayInput.ConsumedThisFrame)return;
        if(Input.GetKeyDown(KeyCode.Escape)){if(Bin!=null&&Bin.AwaitingConfirmation){Bin.CancelDeposit();dirty=true;GameplayInput.ConsumeCurrentFrame();}else Close();return;}
        if(Bin!=null&&Bin.AwaitingConfirmation){if(Input.GetKeyDown(KeyCode.Return)){Bin.ConfirmDeposit();dirty=true;GameplayInput.ConsumeCurrentFrame();}return;}
        if(dragGhost!=null)return;

        if(Input.GetKeyDown(KeyCode.Tab)){storageSelected=!storageSelected;quantity=1;dirty=true;}
        int delta=Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.UpArrow)?-Across:
            Input.GetKeyDown(KeyCode.S)||Input.GetKeyDown(KeyCode.DownArrow)?Across:
            Input.GetKeyDown(KeyCode.A)||Input.GetKeyDown(KeyCode.LeftArrow)?-1:
            Input.GetKeyDown(KeyCode.D)||Input.GetKeyDown(KeyCode.RightArrow)?1:0;
        if(delta!=0)NavigateSlots(delta);
        bool all=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
        if(Input.GetKeyDown(KeyCode.E))Transfer(false,all);
        if(Input.GetKeyDown(KeyCode.R))Transfer(true,all);
        if(Bin==null&&Input.GetKeyDown(KeyCode.Q))StoreAll();
        if(Bin==null&&Input.GetKeyDown(KeyCode.F))TakeAll();
        if(Fridge!=null&&Input.GetKeyDown(KeyCode.T))SortFridge();

    }
    void LateUpdate()
    {
        if(released||bagContent==null)return;
        if(confirmationPanel!=null){confirmationPanel.SetActive(Bin!=null&&Bin.AwaitingConfirmation);if(Bin!=null&&Bin.AwaitingConfirmation)confirmationText.text="Jual barang bernilai tinggi?\n"+Bin.ConfirmationDescription;}
        if(dirty && dragGhost==null){dirty=false;Refresh();}
    }
    public void Close(){Release();gameObject.SetActive(false);Destroy(gameObject);}
    void Release()
    {
        if(released)return;released=true;EndDrag();
        if(inventory!=null)inventory.OnInventoryChanged-=MarkDirty;ToolStorageService.Changed-=MarkDirty;RefrigeratorService.Changed-=MarkDirty;
        HouseStorageService.Changed-=MarkDirty;
        movement?.ReleaseMovementLock(this);clock?.ReleasePause(this);WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale=previousScale;GameplayInput.ConsumeCurrentFrame();if(Instance==this)Instance=null;
        Bin?.ClosePanel();
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
    }
    void OnDisable()=>Release();void OnDestroy()=>Release();
    public void Select(bool storage,int index)
    {
        if(Bin!=null&&Bin.AwaitingConfirmation)return;
        storageSelected=storage;
        if(storage)chestIndex=Mathf.Clamp(index,0,Mathf.Max(0,StoredCount-1));
        else bagIndex=Mathf.Clamp(index,0,inventory.Capacity-1);
        quantity=1;dirty=true;
        int place=storage?chestIndex:bagIndex;if(Fridge!=null)place=(storage?fridgeStoredIndices:fridgeBagIndices).IndexOf(place);
        MenuStage.Reveal(storage?chestScroll:bagScroll,place,Across,Cell,Gap);
    }
    public void ChangeQuantity(int delta){quantity=Mathf.Clamp(quantity+delta,1,Mathf.Max(1,SelectedCount()));RefreshDetails();}
    int SelectedCount()=>storageSelected?(chestIndex>=0&&chestIndex<StoredCount?Stored(chestIndex).count:0):(inventory.GetSlot(bagIndex)?.count??0);
    public void Transfer(bool take,bool entireStack=false)
    {
        if(storageSelected!=take||(Bin!=null&&Bin.AwaitingConfirmation))return;
        int n=entireStack?SelectedCount():quantity;
        MoveStack(take,take?chestIndex:bagIndex,n);
        if(!take&&SelectedCount()==0)ChooseNext();else if(take&&StoredCount==0)storageSelected=false;
        dirty=true;GameplayInput.ConsumeCurrentFrame();
    }
    public void StoreAll(){if(Bin!=null)return;for(int i=inventory.Capacity-1;i>=0;i--){var s=inventory.GetSlot(i);if(s!=null && Accepts(s.item))MoveStack(false,i,s.count);}dirty=true;GameplayInput.ConsumeCurrentFrame();}
    public void TakeAll(){if(Bin!=null)return;for(int i=StoredCount-1;i>=0;i--)MoveStack(true,i,Stored(i).count);dirty=true;GameplayInput.ConsumeCurrentFrame();}

    // ---------- The screen: what is inside on the left, the bag beside it, the chosen thing on the cream card ----------

    const int Across=5, Down=6;
    const float Cell=88f, Gap=12f, Side=Across*(Cell+Gap)-Gap, Left=30f, BagX=Left+Side+74f, CardX=BagX+Side+64f, Top=206f, CardW=400f, CardH=Down*(Cell+Gap)-Gap;
    string Place => Bin!=null?"Kotak jual":Chest!=null?"Rak alat":Fridge!=null?"Kulkas":"Peti rumah";

    void Build()
    {
        var canvas=gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=460; HudCover.Put(gameObject);
        var scaler=gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new(1920,1080);scaler.matchWidthOrHeight=.5f;
        gameObject.AddComponent<GraphicRaycaster>();if(EventSystem.current==null)new GameObject("EventSystem_Storage",typeof(EventSystem),typeof(StandaloneInputModule));
        MenuStage.Behind(transform);
        var safe=GameplayHUDStyle.Rect("Safe Area",transform,Vector2.zero,Vector2.one);safe.gameObject.AddComponent<SafeAreaFitter>();
        var sheet=MenuStage.Sheet("Storage",safe,CardX+CardW+Left,1000);
        kindText=MenuStage.Title(sheet,Place,null,MainMenuIcon.Kind.Box,Left,46);
        if(Fridge!=null)BuildFridgeTabs(sheet);
        chestCount=Head(sheet,Place,Left);bagCount=Head(sheet,"Tas",BagX);
        var chestArea=DropArea(sheet,true,Left);var bagArea=DropArea(sheet,false,BagX);
        chestContent=MenuStage.Field("Inside",chestArea,20,20,Across,Down,Cell,Gap,out chestScroll);
        bagContent=MenuStage.Field("Bag",bagArea,20,20,Across,Down,Cell,Gap,out bagScroll);

        var card=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
        illustration=MenuStage.Picture(card,(CardW-164)*.5f,20,164);
        title=MenuStage.Words(card,"",29,26,190,CardW-52,40,GameLook.Brown,TextAlignmentOptions.Center);
        detail=MenuStage.Words(card,"",18,30,232,CardW-60,84,GameLook.BrownSoft,TextAlignmentOptions.Top,true);
        stars=ConnectStyle.Px("Stars",card,0,322,0,20);
        counts=MenuStage.Words(card,"",18,20,346,CardW-40,28,GameLook.BrownSoft,TextAlignmentOptions.Center);
        price=MenuStage.Price(card,20,374,CardW-40,34,23,GameLook.Action,TextAnchor.MiddleCenter);
        MenuStage.Press(card,"−",null,34,418,54,54,false,()=>ChangeQuantity(-1),30);
        amount=MenuStage.Words(card,"1",30,92,418,76,54,GameLook.Brown,TextAlignmentOptions.Center);
        MenuStage.Press(card,"+",null,172,418,54,54,false,()=>ChangeQuantity(1),30);
        MenuStage.Press(card,"Semua",null,244,418,122,54,false,()=>ChangeQuantity(99999),21);
        storeButton=MenuStage.Press(card,Bin!=null?"Jual":"Simpan","E",30,498,CardW-60,66,true,()=>Transfer(false));
        takeButton=MenuStage.Press(card,Bin!=null?"Ambil lagi":"Ambil","R",30,498,CardW-60,66,true,()=>Transfer(true));

        feedback=MenuStage.Words(sheet,"",22,Left,Top+CardH+26,CardX+CardW-Left,36,GameLook.Orange);
        if(Bin!=null)shippingTotal=MenuStage.Words(sheet,"",24,Left,Top+CardH+62,CardX+CardW-Left,38,GameLook.Gold);
        var keys=new List<(string,string,System.Action)>();
        if(Bin==null){keys.Add(("Q","Simpan semua",StoreAll));keys.Add(("F","Ambil semua",TakeAll));}
        if(Fridge!=null)keys.Add(("T","Rapikan",SortFridge));
        keys.Add(("Tab","Ganti sisi",null));keys.Add(("Esc","Tutup",Close));
        MenuStage.Hints(safe,keys.ToArray());
        if(Bin!=null)BuildConfirmation(safe);
        ChooseFirst();Canvas.ForceUpdateCanvases();
    }
    /// <summary>Starts on something that can be moved: first in the bag, else inside.</summary>
    void ChooseFirst()
    {
        for(int i=0;i<inventory.Capacity;i++){var s=inventory.GetSlot(i);if(s?.item!=null&&s.count>0&&Accepts(s.item)){bagIndex=i;return;}}
        storageSelected=StoredCount>0;
    }
    void ChooseNext()
    {
        for(int n=1;n<inventory.Capacity;n++){int i=(bagIndex+n)%inventory.Capacity;var s=inventory.GetSlot(i);if(s?.item!=null&&s.count>0&&Accepts(s.item)){bagIndex=i;quantity=1;return;}}
    }
    TMP_Text Head(RectTransform sheet,string text,float x)
    {
        var name=MenuStage.Words(sheet,text,25,x+2,Top-54,Side*.6f,38,Color.white);
        if(text=="Tas")bagHead=name;else chestHead=name;
        return MenuStage.Words(sheet,"",21,x+Side*.5f,Top-54,Side*.5f-2,38,GameLook.Faint,TextAlignmentOptions.MidlineRight);
    }
    /// <summary>Things may be dropped between the tiles too.</summary>
    RectTransform DropArea(RectTransform sheet,bool storage,float x)
    {
        var area=ConnectStyle.Px(storage?"Inside Area":"Bag Area",sheet,x-20,Top-20,Side+40,CardH+40);
        area.gameObject.AddComponent<Image>().color=Color.clear;area.gameObject.AddComponent<StorageSlotDragHandler>().Initialize(this,storage,-1);
        return area;
    }
    void BuildConfirmation(RectTransform safe)
    {
        confirmationPanel=GameplayHUDStyle.Rect("Valuable Item Confirmation",safe,Vector2.zero,Vector2.one).gameObject;
        confirmationPanel.AddComponent<Image>().color=new(0,0,0,.5f);
        var card=MenuStage.Card(MenuStage.Sheet("Confirmation",confirmationPanel.transform,640,330),0,0,640,330);
        confirmationText=MenuStage.Words(card,"",25,40,34,560,170,GameLook.Brown,TextAlignmentOptions.Center,true);
        MenuStage.Press(card,"Batal",null,40,228,270,66,false,()=>{Bin.CancelDeposit();dirty=true;});
        MenuStage.Press(card,"Jual",null,330,228,270,66,true,()=>{Bin.ConfirmDeposit();dirty=true;GameplayInput.ConsumeCurrentFrame();});
        confirmationPanel.SetActive(false);
    }
    void Refresh()
    {
        bagIndex=Mathf.Clamp(bagIndex,0,inventory.Capacity-1);chestIndex=Mathf.Clamp(chestIndex,0,Mathf.Max(0,StoredCount-1));
        bagCount.text=$"{inventory.UsedSlots} / {inventory.Capacity}";chestCount.text=Bin!=null||Chest!=null?$"{StoredCount} jenis":$"{StoredCount} / {StorageCapacity}";
        if(Fridge!=null)RefreshFridgeIndices();
        PaintSide(false,bagContent,bagTiles,inventory.Capacity);
        PaintSide(true,chestContent,chestTiles,StorageCapacity);
        bagHead.color=storageSelected?GameLook.Faint:Color.white;chestHead.color=storageSelected?Color.white:GameLook.Faint;
        RefreshDetails();
    }
    void PaintSide(bool storage,RectTransform content,List<MenuStage.Tile> tiles,int count)
    {
        var indices=storage?fridgeStoredIndices:fridgeBagIndices;
        if(Fridge!=null)count=indices.Count;
        while(tiles.Count<count)
        {
            int place=tiles.Count;var spot=MenuStage.Spot(place,Across,Cell,Gap);
            var made=MenuStage.MakeTile("Slot "+place,content,spot.x,spot.y,Cell,()=>Select(storage,Fridge!=null?(storage?fridgeStoredIndices:fridgeBagIndices)[place]:place));
            made.rect.gameObject.AddComponent<StorageSlotDragHandler>();tiles.Add(made);
        }
        for(int i=0;i<tiles.Count;i++)
        {
            var tile=tiles[i];tile.rect.gameObject.SetActive(i<count);if(i>=count)continue;
            int index=Fridge!=null?indices[i]:i;var s=storage?Stored(index):inventory.GetSlot(index);bool some=s?.item!=null&&s.count>0;
            tile.rect.GetComponent<StorageSlotDragHandler>().Initialize(this,storage,index);
            tile.Paint(some?s.item.icon:null,some&&s.count>1?s.count.ToString():"",some?s.item.itemName:"",storageSelected==storage&&(storage?chestIndex:bagIndex)==index,some&&!storage&&!Accepts(s.item));tile.Rate(some?s.qualityStars:0);
        }
        MenuStage.Tall(content,count,Across,Cell,Gap);
    }
    void RefreshDetails()
    {
        if(shippingTotal!=null)shippingTotal.text=$"Total {Bin.PendingEstimatedValue.ToString("N0",Indonesian)} G, uangnya datang besok pagi";
        var s=storageSelected?Stored(chestIndex):inventory.GetSlot(bagIndex);if(s!=null&&(s.item==null||s.count<=0))s=null;
        var item=s?.item;bool fits=item!=null&&Accepts(item);
        quantity=Mathf.Clamp(quantity,1,Mathf.Max(1,SelectedCount()));amount.text=quantity.ToString();
        MenuStage.Show(illustration,MenuStage.Art(item));
        string name="Pilih barang",text="Pilih barang dari tas atau dari sini.";if(s!=null)MenuStage.Describe(s,inventory.GetComponent<PlayerStatusSystem>(),out name,out text);
        if(item!=null&&!storageSelected&&!fits)text=Bin!=null?"Barang ini tidak bisa dijual.":Chest!=null?"Rak ini hanya untuk alat.":Fridge!=null?"Barang ini tidak bisa masuk kulkas.":"Barang ini tidak bisa disimpan di sini.";
        title.text=name;detail.text=text;
        counts.text=item==null?"":$"Di tas {inventory.GetCount(item)}   ·   {(Fridge!=null?"Di kulkas":Chest!=null?"Di rak":Bin!=null?"Di kotak":"Di peti")} {StorageCount(item)}";
        int shine=item!=null?s.qualityStars:0;MenuStage.Stars(stars,shine,20,GameLook.Action);stars.anchoredPosition=new((CardW-5*21f)*.5f,stars.anchoredPosition.y);
        bool sells=item!=null&&item.CanSellAtMarket;price.transform.parent.gameObject.SetActive(sells);
        if(sells)price.text=(Bin!=null&&storageSelected&&chestIndex<Bin.Listings.Count?Bin.Listings[chestIndex].unitPriceSnapshot:item.GetMarketSellPrice(s.qualityStars,s.fishSizeCm)).ToString("N0",Indonesian)+" G";
        storeButton.gameObject.SetActive(!storageSelected);takeButton.gameObject.SetActive(storageSelected);
        storeButton.interactable=!storageSelected&&fits;takeButton.interactable=storageSelected&&item!=null;feedback.text=Feedback;
    }
    static readonly System.Globalization.CultureInfo Indonesian=System.Globalization.CultureInfo.GetCultureInfo("id-ID");
    int StorageCount(ItemSO item){int count=0;for(int i=0;i<StoredCount;i++){var e=Stored(i);if(e.item==item)count+=e.count;}return count;}
    public void BeginDrag(bool storage,int index,PointerEventData pointer)
    {
        if(Bin!=null&&Bin.AwaitingConfirmation)return;EndDrag();if(pointer.button!=PointerEventData.InputButton.Left)return;
        var source=storage?Stored(index):inventory.GetSlot(index);
        if(source==null || source.count<=0 || (!storage && !Accepts(source.item)))return;
        dragStorage=storage;dragIndex=index;
        dragStack=new ItemStack{item=source.item,count=source.count,qualityStars=source.qualityStars,fishSizeCm=source.fishSizeCm,fishWeightKg=source.fishWeightKg};
        var ghost=GameplayHUDStyle.Rect("Dragged Item",transform,new(.5f,.5f),new(.5f,.5f));ghost.sizeDelta=new(100,100);dragGhost=ghost.gameObject;
        var group=dragGhost.AddComponent<CanvasGroup>();group.blocksRaycasts=false;group.interactable=false;
        MenuStage.Show(MenuStage.Picture(ghost,0,0,100),source.item.icon);
        if(source.item.icon==null)MenuStage.Words(ghost,source.item.itemName,18,0,0,100,100,Color.white,TextAlignmentOptions.Center,true);
        if(source.count>1)MenuStage.Words(ghost,source.count.ToString(),22,0,70,100,30,Color.white,TextAlignmentOptions.MidlineRight);
        UpdateDrag(pointer);
    }
    public void UpdateDrag(PointerEventData pointer)
    {
        if(dragGhost==null)return;
        if(RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,pointer.position,pointer.pressEventCamera,out var point))
            ((RectTransform)dragGhost.transform).anchoredPosition=point;
    }
    public bool Drop(bool destinationStorage,int destinationIndex=-1)
    {
        if(dragGhost==null || dragIndex<0||(Bin!=null&&Bin.AwaitingConfirmation))return false;
        var source=dragStorage?Stored(dragIndex):inventory.GetSlot(dragIndex);
        bool valid=source!=null && source.item==dragStack.item && source.count==dragStack.count && source.qualityStars==dragStack.qualityStars && source.fishSizeCm==dragStack.fishSizeCm && source.fishWeightKg==dragStack.fishWeightKg;
        bool moved=false;
        if(valid && destinationStorage!=dragStorage)moved=MoveStack(dragStorage,dragIndex,dragStack.count);
        else if(valid && !dragStorage && !destinationStorage && destinationIndex>=0)moved=inventory.SwapSlots(dragIndex,destinationIndex);
        EndDrag();dirty=true;GameplayInput.ConsumeCurrentFrame();return moved;
    }
    public void EndDrag(){if(dragGhost!=null){dragGhost.SetActive(false);Destroy(dragGhost);}dragGhost=null;dragIndex=-1;dragStack=null;}
}
