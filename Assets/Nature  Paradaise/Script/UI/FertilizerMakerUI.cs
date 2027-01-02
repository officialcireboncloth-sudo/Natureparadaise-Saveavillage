using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Four fertilizers, what they take, and a button that makes them at once.</summary>
[DefaultExecutionOrder(-9400)]
public sealed class FertilizerMakerUI : MonoBehaviour
{
    public static FertilizerMakerUI Instance { get; private set; }
    public FertilizerProcessor Machine { get; private set; }
    public int SelectedIndex { get; private set; }
    public int Quantity { get; private set; } = 1;
    public bool CanProduce => craft != null && craft.interactable;
    Inventory bag; PlayerController player; TimeManager clock; FertilizerMakerTheme theme;
    bool closing, dirty; float priorScale; bool priorCursor; CursorLockMode priorLock;
    FertilizerRecipe[] Recipes => Machine != null && Machine.Catalog != null ? Machine.Catalog.makerRecipes : null;
    FertilizerRecipe Selected => Recipes != null && SelectedIndex < Recipes.Length ? Recipes[SelectedIndex] : null;

    public static bool Show(FertilizerProcessor machine, Inventory inventory)
    {
        if (Instance != null || machine == null || inventory == null || inventory.GetComponent<PlayerController>() == null) return false;
        var ui = new GameObject("Fertilizer Maker UI",typeof(RectTransform)).AddComponent<FertilizerMakerUI>();
        Instance = ui; ui.Machine=machine;ui.bag=inventory;ui.player=inventory.GetComponent<PlayerController>();ui.clock=TimeManager.Instance;
        ui.priorScale=Time.timeScale;ui.priorCursor=Cursor.visible;ui.priorLock=Cursor.lockState;
        ui.player.AcquireMovementLock(ui);ui.clock?.AcquirePause(ui);WorldInteractionPrompt.AcquireSuppression(ui);
        Time.timeScale=0;Cursor.visible=true;Cursor.lockState=CursorLockMode.None;
        try
        {
            ui.theme=GameLook.Theme(Resources.Load<FertilizerMakerTheme>("UI/Fertilizer Maker Theme"));
            ui.Build();inventory.OnInventoryChanged+=ui.MarkDirty;ui.Refresh();GameplayInput.ConsumeCurrentFrame();return true;
        }
        catch {ui.Close();throw;}
    }
    void MarkDirty()=>dirty=true;
    void Update()
    {
        if(closing)return;
        if(Machine==null||!Machine.isActiveAndEnabled||bag==null||player==null||LoadingScreen.IsVisible){Close();return;}
        if(dirty)Refresh();
#if UNITY_EDITOR
        if(UnityEditor.EditorWindow.focusedWindow==null||UnityEditor.EditorWindow.focusedWindow.GetType().Name!="GameView")return;
#endif
        if(GameplayInput.ConsumedThisFrame)return;
        if(Input.GetKeyDown(KeyCode.Escape)){Close();return;}
        if(Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.S)||Input.GetKeyDown(KeyCode.DownArrow))SelectRecipe((SelectedIndex+2)%4);
        else if(Input.GetKeyDown(KeyCode.A)||Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.D)||Input.GetKeyDown(KeyCode.RightArrow))SelectRecipe(SelectedIndex^1);
        else if(Input.GetKeyDown(KeyCode.Q)||Input.GetKeyDown(KeyCode.Minus))SetQuantity(Quantity-1);
        else if(Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(KeyCode.Equals))SetQuantity(Quantity+1);
        else if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))Produce();
    }
    public void SelectRecipe(int index)
    {
        if(Recipes==null||index<0||index>=Recipes.Length)return;
        SelectedIndex=index;Quantity=1;Refresh();Consume();
    }
    public void SetQuantity(int amount){Quantity=Mathf.Clamp(amount,1,FertilizerMakerService.MaximumBatch);Refresh();Consume();}
    public bool Produce()
    {
        if(closing)return false;
        bool success=FertilizerMakerService.TryMake(bag,Selected,Quantity,out string message);
        Refresh();feedback.text=message;Consume();return success;
    }
    static void Consume(){EventSystem.current?.SetSelectedGameObject(null);GameplayInput.ConsumeCurrentFrame();}
    // ---------- The screen: the four fertilizers as big tiles, the chosen one on the cream card ----------

    const float Left=30f, Big=250f, Top=150f, CardX=Left+2*Big+16f+70f, CardW=520f, CardH=720f;
    readonly List<MenuStage.Tile> choices=new();
    RectTransform needs;
    TMP_Text title,about,quantityLabel,outputLabel,feedback,said;
    Image picture;
    Button craft,minus,plus,legacy;

    static Sprite Picture(FertilizerMakerTheme theme,ItemSO item,int index)
    {
        Sprite sprite=theme!=null&&theme.fertilizerIcons!=null&&index<theme.fertilizerIcons.Length?theme.fertilizerIcons[index]:null;
        return sprite!=null?sprite:MenuStage.Art(item);
    }
    Sprite Picture(FertilizerIngredient ingredient)
    {
        var item=ingredient.item;if(item!=null&&item.icon!=null)return item.icon;if(theme==null)return null;
        return item!=null&&item.category==ItemCategory.Fish?theme.fishIcon:ingredient.alternatives!=null&&ingredient.alternatives.Length>0?theme.manureIcon:item!=null&&item.Id.Contains("shell")?theme.shellIcon:theme.mineralIcon;
    }
    void Refresh()
    {
        dirty=false;var recipe=Selected;bool valid=recipe?.output!=null;
        for(int i=0;i<choices.Count;i++)
        {
            var r=Recipes!=null&&i<Recipes.Length?Recipes[i]:null;
            choices[i].Paint(r?.output!=null?Picture(theme,r.output,i):null,"",r?.output!=null?r.output.itemName:"Belum ada",i==SelectedIndex,i!=SelectedIndex&&!(r?.output!=null&&FertilizerMakerService.CanMake(bag,r,1,out _)));
        }
        title.text=valid?recipe.output.itemName:"Resep belum ada";about.text=valid?recipe.output.inventoryDescription:"";MenuStage.Show(picture,valid?Picture(theme,recipe.output,SelectedIndex):null);
        quantityLabel.text=Quantity.ToString();outputLabel.text=valid?$"Jadi {Quantity*recipe.outputCount}":"";
        var rows=new List<(Sprite,string,string,bool)>();
        if(valid&&recipe.ingredients!=null)foreach(var ingredient in recipe.ingredients){int have=FertilizerMakerService.Available(bag,ingredient);long need=(long)ingredient.amount*Quantity;rows.Add((Picture(ingredient),ingredient.DisplayName,$"{have} / {need}",have>=need));}
        MenuStage.Needs(needs,rows);
        string reason="Resepnya belum lengkap";craft.interactable=valid&&FertilizerMakerService.CanMake(bag,recipe,Quantity,out reason);
        said.text=craft.interactable?"":reason;feedback.text="";
        minus.interactable=Quantity>1;plus.interactable=Quantity<FertilizerMakerService.MaximumBatch;legacy.gameObject.SetActive(Machine.Jobs.Count>0);
    }
    void Build()
    {
        var safe=MenuStage.Open(gameObject,725);var sheet=MenuStage.Sheet("Fertilizer Maker",safe,CardX+CardW+Left,1010);
        MenuStage.Title(sheet,"Pembuat pupuk",null,MainMenuIcon.Kind.Sprout,Left,46);
        for(int i=0;i<4;i++){int index=i;choices.Add(MenuStage.MakeTile("Recipe "+i,sheet,Left+i%2*(Big+16),Top+i/2*(Big+16),Big,()=>SelectRecipe(index),true));}
        legacy=MenuStage.GlassPill(sheet,"Ambil hasil lama",null,Left,Top+2*Big+40,Big,58,()=>{string text=Machine.TryCollect()?"Hasil lama masuk tas.":"Belum selesai atau tas penuh.";Refresh();feedback.text=text;Consume();});
        feedback=MenuStage.Words(sheet,"",22,Left,Top+CardH+20,CardX+CardW-Left,36,GameLook.Orange);
        var card=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
        picture=MenuStage.Picture(card,28,22,140);title=MenuStage.Words(card,"",30,188,30,CardW-214,42,GameLook.Brown);about=MenuStage.Words(card,"",18,188,76,CardW-214,92,GameLook.BrownSoft,TextAlignmentOptions.TopLeft,true);
        MenuStage.Words(card,"Bahan",21,30,178,200,36,GameLook.Action);needs=MenuStage.CardList(card,26,218,CardW-44,284);
        quantityLabel=MenuStage.Stepper(card,30,524,()=>SetQuantity(Quantity-1),()=>SetQuantity(Quantity+1),out minus,out plus);
        outputLabel=MenuStage.Words(card,"",23,240,524,CardW-270,54,GameLook.Brown,TextAlignmentOptions.MidlineRight);
        craft=MenuStage.Press(card,"Buat","Enter",30,604,CardW-60,68,true,()=>Produce());said=MenuStage.Words(card,"",17,24,678,CardW-48,28,MenuStage.Missing,TextAlignmentOptions.Center);
        MenuStage.Hints(safe,("WASD","Pilih pupuk",null),("Q E","Jumlah",null),("Esc","Tutup",Close));
    }
    public void Close()
    {
        if(closing)return;closing=true;
        if(bag!=null)bag.OnInventoryChanged-=MarkDirty;
        player?.ReleaseMovementLock(this);clock?.ReleasePause(this);WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale=priorScale;Cursor.visible=priorCursor;Cursor.lockState=priorLock;
        if(Instance==this)Instance=null;Consume();gameObject.SetActive(false);Release(gameObject);
    }
    static void Release(Object value){if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
    void OnDisable(){if(Instance==this)Close();}
    void OnDestroy(){if(Instance==this)Close();}
}
