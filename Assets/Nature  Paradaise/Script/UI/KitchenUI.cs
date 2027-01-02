using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-9500)]
public sealed class KitchenUI : MonoBehaviour
{
    public static KitchenUI Instance {get;private set;}
    public KitchenSet Stove {get;private set;}
    public KitchenRecipeSO SelectedRecipe => selected>=0&&selected<KitchenService.Recipes.Count?KitchenService.Recipes[selected]:null;
    public int Batches => batches;
    Inventory inventory;PlayerController player;TimeManager clock;KitchenTheme theme;
    int selected,batches=1;bool released,dirty=true;float previousScale,nextRefresh;
    bool previousCursor;CursorLockMode previousLock;
    Canvas mapCanvas;bool previousMapEnabled;
    ScrollRect recipeScroll;RectTransform recipeContent,ingredientContent;
    readonly List<MenuStage.Tile> recipeTiles=new();
    sealed class IngredientRow { public ItemSO item; public TMP_Text count; }
    readonly List<IngredientRow> ingredientRows=new();
    TMP_Text known,title,description,needs,requirements,amount,result,feedback;
    Image resultImage;Button cookButton;string message="";
    public static void Show(KitchenSet stove)
    {
        if(Instance!=null||stove==null||stove.PlayerInventory==null||!stove.isActiveAndEnabled||!KitchenService.IsUnlocked||WorldInteractionPrompt.IsSuppressed)return;
        var ui=new GameObject("Kitchen UI",typeof(RectTransform)).AddComponent<KitchenUI>();Instance=ui;ui.Stove=stove;ui.inventory=stove.PlayerInventory;
        ui.player=ui.inventory.GetComponent<PlayerController>();ui.clock=TimeManager.Instance;ui.previousScale=Time.timeScale;
        ui.previousCursor=Cursor.visible;ui.previousLock=Cursor.lockState;Cursor.visible=true;Cursor.lockState=CursorLockMode.None;
        ui.player?.AcquireMovementLock(ui);ui.clock?.AcquirePause(ui);WorldInteractionPrompt.AcquireSuppression(ui);Time.timeScale=0;
        ui.inventory.OnInventoryChanged+=ui.MarkDirty;RefrigeratorService.Changed+=ui.MarkDirty;KitchenService.Changed+=ui.MarkDirty;
        GameplayInput.ConsumeCurrentFrame();ui.Build();ui.Refresh();
        FindFirstObjectByType<HUDManager>()?.SetModalContextVisible(true);
        FindFirstObjectByType<GameplayPauseMenu>()?.SetModalContextVisible(true);
        ui.mapCanvas=FindFirstObjectByType<WorldMapUI>()?.GetComponent<Canvas>();if(ui.mapCanvas!=null){ui.previousMapEnabled=ui.mapCanvas.enabled;ui.mapCanvas.enabled=false;}
    }
    void MarkDirty()=>dirty=true;
    void Update()
    {
        if(released)return;
        if(Stove==null||!Stove.isActiveAndEnabled||inventory==null||!KitchenService.IsUnlocked){Close();return;}
        if(dirty||Time.unscaledTime>=nextRefresh){dirty=false;nextRefresh=Time.unscaledTime+.25f;Refresh();}
#if UNITY_EDITOR
        var focus=UnityEditor.EditorWindow.focusedWindow;if(focus==null||focus.GetType().Name!="GameView")return;
#else
        if(!Application.isFocused)return;
#endif
        if(GameplayInput.ConsumedThisFrame)return;
        if(Input.GetKeyDown(KeyCode.Escape)){Close();return;}
        int step=Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.UpArrow)?-Across:Input.GetKeyDown(KeyCode.S)||Input.GetKeyDown(KeyCode.DownArrow)?Across:
            Input.GetKeyDown(KeyCode.A)||Input.GetKeyDown(KeyCode.LeftArrow)?-1:Input.GetKeyDown(KeyCode.D)||Input.GetKeyDown(KeyCode.RightArrow)?1:0;
        if(step!=0&&selected+step>=0&&selected+step<KitchenService.Recipes.Count)SelectRecipe(selected+step);
        if(Input.GetKeyDown(KeyCode.Q)||Input.GetKeyDown(KeyCode.Minus)||Input.GetKeyDown(KeyCode.KeypadMinus))ChangeQuantity(-1);
        if(Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(KeyCode.Equals)||Input.GetKeyDown(KeyCode.KeypadPlus))ChangeQuantity(1);
        if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))Cook();
    }
    public void SelectRecipe(int index)
    {
        selected=Mathf.Clamp(index,0,Mathf.Max(0,KitchenService.Recipes.Count-1));batches=1;message="";Refresh();
        MenuStage.Reveal(recipeScroll,selected,Across,Cell,Gap);
        GameplayInput.ConsumeCurrentFrame();
    }
    public void ChangeQuantity(int delta){batches=Mathf.Clamp(batches+delta,1,99);message="";Refresh();GameplayInput.ConsumeCurrentFrame();}
    public bool Cook()
    {
        bool success=KitchenService.TryCook(inventory,SelectedRecipe,batches,out message);Refresh();GameplayInput.ConsumeCurrentFrame();return success;
    }
    public void Close()
    {
        if(released)return;released=true;
        if(inventory!=null)inventory.OnInventoryChanged-=MarkDirty;RefrigeratorService.Changed-=MarkDirty;KitchenService.Changed-=MarkDirty;
        player?.ReleaseMovementLock(this);clock?.ReleasePause(this);WorldInteractionPrompt.ReleaseSuppression(this);Time.timeScale=previousScale;
        Cursor.visible=previousCursor;Cursor.lockState=previousLock;if(Instance==this)Instance=null;
        FindFirstObjectByType<HUDManager>()?.SetModalContextVisible(false);
        FindFirstObjectByType<GameplayPauseMenu>()?.SetModalContextVisible(false);
        if(mapCanvas!=null)mapCanvas.enabled=previousMapEnabled;
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
        GameplayInput.ConsumeCurrentFrame();gameObject.SetActive(false);Destroy(gameObject);
    }
    void OnDisable()=>Close();void OnDestroy()=>Close();
    // ---------- The screen: every recipe as a tile, the chosen one on the cream card ----------

    const int Across=4, Down=4;
    const float Cell=160f, Gap=16f, Left=30f, Top=150f, CardX=Left+Across*(Cell+Gap)-Gap+70f, CardW=520f, CardH=Down*(Cell+Gap)-Gap;
    static readonly Color Enough=new(.30f,.50f,.20f), Missing=new(.76f,.27f,.19f);

    void Build()
    {
        theme=GameLook.Theme(Resources.Load<KitchenTheme>("UI/KitchenTheme"));
        var canvas=gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=470; HudCover.Put(gameObject);
        var scaler=gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new(1920,1080);scaler.matchWidthOrHeight=.5f;
        gameObject.AddComponent<GraphicRaycaster>();if(EventSystem.current==null)new GameObject("EventSystem_Kitchen",typeof(EventSystem),typeof(StandaloneInputModule));
        MenuStage.Behind(transform);
        var safe=GameplayHUDStyle.Rect("Safe Area",transform,Vector2.zero,Vector2.one);safe.gameObject.AddComponent<SafeAreaFitter>();
        var sheet=MenuStage.Sheet("Kitchen",safe,CardX+CardW+Left,980);
        known=MenuStage.Title(sheet,"Memasak",null,MainMenuIcon.Kind.Fire,Left,52);
        recipeContent=MenuStage.Field("Recipes",sheet,Left,Top,Across,Down,Cell,Gap,out recipeScroll);
        BuildRecipes();

        var card=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
        resultImage=MenuStage.Picture(card,26,22,150);
        title=MenuStage.Words(card,"",30,194,30,CardW-220,42,GameLook.Brown);
        description=MenuStage.Words(card,"",18,194,76,CardW-220,100,GameLook.BrownSoft,TextAlignmentOptions.TopLeft,true);
        needs=MenuStage.Words(card,"Bahan",21,30,186,120,32,GameLook.Action);
        MenuStage.Words(card,"dari tas dan kulkas",17,150,186,CardW-180,32,GameLook.BrownSoft,TextAlignmentOptions.MidlineRight);
        ingredientContent=ConnectStyle.Scroll("Ingredients",card,26,222,CardW-44,232,out var list);
        list.verticalScrollbar.GetComponent<Image>().color=new Color(.25f,.15f,.07f,.08f);list.verticalScrollbar.targetGraphic.color=new Color(.25f,.15f,.07f,.35f);list.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        requirements=MenuStage.Words(card,"",17.5f,30,462,CardW-60,50,GameLook.BrownSoft,TextAlignmentOptions.MidlineLeft,true);
        MenuStage.Press(card,"−",null,30,522,54,54,false,()=>ChangeQuantity(-1),30);
        amount=MenuStage.Words(card,"1",30,88,522,72,54,GameLook.Brown,TextAlignmentOptions.Center);
        MenuStage.Press(card,"+",null,164,522,54,54,false,()=>ChangeQuantity(1),30);
        result=MenuStage.Words(card,"",20,236,522,CardW-262,54,GameLook.Brown,TextAlignmentOptions.MidlineRight);
        cookButton=MenuStage.Press(card,"Masak","Enter",30,594,CardW-60,64,true,()=>Cook());
        feedback=MenuStage.Words(card,"",17,26,660,CardW-52,26,Missing,TextAlignmentOptions.Center);
        MenuStage.Hints(safe,("WASD","Pilih resep",null),("Q E","Jumlah",null),("Esc","Tutup",Close));
        Canvas.ForceUpdateCanvases();
    }
    void BuildRecipes()
    {
        foreach(var old in recipeTiles){old.rect.gameObject.SetActive(false);Destroy(old.rect.gameObject);}recipeTiles.Clear();
        for(int i=0;i<KitchenService.Recipes.Count;i++)
        {
            int index=i;var spot=MenuStage.Spot(i,Across,Cell,Gap);
            recipeTiles.Add(MenuStage.MakeTile("Recipe "+i,recipeContent,spot.x,spot.y,Cell,()=>SelectRecipe(index),true));
        }
        MenuStage.Tall(recipeContent,recipeTiles.Count,Across,Cell,Gap);
    }
    void Refresh()
    {
        if(title==null)return;if(recipeTiles.Count!=KitchenService.Recipes.Count)BuildRecipes();
        selected=Mathf.Clamp(selected,0,Mathf.Max(0,KitchenService.Recipes.Count-1));var recipe=SelectedRecipe;
        bool learned=recipe!=null&&KitchenService.IsLearned(recipe);int learnedCount=0;
        for(int i=0;i<recipeTiles.Count;i++)
        {
            // What can be cooked right now is clear, the rest is dim.
            var data=KitchenService.Recipes[i];bool knows=KitchenService.IsLearned(data);if(knows)learnedCount++;
            recipeTiles[i].Paint(knows?data.ResultIcon:theme?.lockedRecipeIcon,"",knows?data.DisplayName:"???",i==selected,i!=selected&&!(knows&&KitchenService.CanCook(inventory,data,1,out _)));
        }
        known.text=$"{learnedCount} / {recipeTiles.Count} resep";
        title.text=learned?recipe.DisplayName:recipe==null?"Belum ada resep":"???";
        description.text=learned?recipe.description:"Pelajari resep ini dulu untuk melihat bahannya.";
        MenuStage.Show(resultImage,learned?recipe.ResultIllustration:theme?.lockedRecipeIcon);amount.text=batches.ToString();
        var ingredients=learned&&recipe.ingredients!=null?recipe.ingredients.Where(v=>v?.item!=null&&v.amount>0).GroupBy(v=>v.item).ToArray():null;
        int count=ingredients?.Length??0;needs.gameObject.SetActive(count>0);
        bool rebuild=ingredientRows.Count!=count;
        if(!rebuild)for(int i=0;i<count;i++)if(ingredientRows[i].item!=ingredients[i].Key){rebuild=true;break;}
        if(rebuild)
        {
            foreach(Transform child in ingredientContent){child.gameObject.SetActive(false);Destroy(child.gameObject);}ingredientRows.Clear();
            ingredientContent.sizeDelta=new(ingredientContent.sizeDelta.x,count*58f);ingredientContent.anchoredPosition=Vector2.zero;float w=ingredientContent.sizeDelta.x;
            for(int i=0;i<count;i++)
            {
                var item=ingredients[i].Key;var row=ConnectStyle.Px("Ingredient "+item.Id,ingredientContent,0,i*58,w,52);ConnectStyle.Fill(row,new Color(.25f,.15f,.07f,.07f),16);
                MenuStage.Show(MenuStage.Picture(row,10,5,42),item.icon);MenuStage.Words(row,item.itemName,20,64,0,w-190,52,GameLook.Brown);
                ingredientRows.Add(new IngredientRow{item=item,count=MenuStage.Words(row,"",21,w-130,0,114,52,Enough,TextAlignmentOptions.MidlineRight)});
            }
        }
        for(int i=0;i<count;i++)
        {
            var group=ingredients[i];var view=ingredientRows[i];int have=KitchenIngredientService.GetAvailableCount(inventory,group.Key);long need=(long)group.Sum(v=>v.amount)*batches;
            view.count.text=$"{have} / {need}";view.count.color=have>=need?Enough:Missing;
        }
        bool allowed=KitchenService.CanCook(inventory,recipe,batches,out string reason);cookButton.interactable=allowed;
        requirements.text=learned?$"{recipe.baseCookingMinutes+(batches-1)*5} menit   ·   Dapur Lv.{recipe.requiredKitchenLevel}   ·   {KitchenService.FormatEquipment(recipe.requiredEquipment)}":"";
        result.text=learned?$"Jadi {(long)recipe.resultAmount*batches}   ·   Mutu {KitchenService.CalculateOutputQuality(inventory,recipe,batches)}/5":"";
        feedback.text=!string.IsNullOrEmpty(message)?message:allowed?"":reason;
    }
}
