using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-9500)]
public sealed class FeedMakerUI : MonoBehaviour
{
    public static FeedMakerUI Instance { get; private set; }
    public FeedMaker Machine { get; private set; }
    Inventory inventory;
    FeedMakerTheme theme;
    readonly List<int> recipes=new();
    int category,recipePosition,batches=1;
    float previousScale,nextRefresh;
    bool released;
    public int SelectedRecipeIndex=>recipes.Count==0?-1:recipes[recipePosition];
    public int ProductionQuantity=>batches;
    FeedRecipe Recipe=>SelectedRecipeIndex<0?null:Machine.Catalog.recipes[SelectedRecipeIndex];
    public static void Show(FeedMaker machine,Inventory source)
    {
        if(Instance!=null||machine==null||source==null)return;
        var ui=new GameObject("Feed Maker UI",typeof(RectTransform)).AddComponent<FeedMakerUI>();
        Instance=ui;ui.Machine=machine;ui.inventory=source;ui.previousScale=Time.timeScale;Time.timeScale=0;
        ui.Build();ui.SelectCategory(machine.HasDedicatedOutput?Category(machine.DedicatedFeedKind):0);
    }
    void Update()
    {
        if(released)return;
        if(Machine==null||inventory==null){Dispose();return;}
        if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.25f;Refresh();}
#if UNITY_EDITOR
        var focus=UnityEditor.EditorWindow.focusedWindow;if(focus==null||focus.GetType().Name!="GameView")return;
#else
        if(!Application.isFocused)return;
#endif
        if(GameplayInput.ConsumedThisFrame)return;
        if(Input.GetKeyDown(KeyCode.Escape)){Dispose();return;}
        if(Input.GetKeyDown(KeyCode.A))CycleCategory(-1);
        if(Input.GetKeyDown(KeyCode.D))CycleCategory(1);
        if(Input.GetKeyDown(KeyCode.W))ChangeQuantity(1);
        if(Input.GetKeyDown(KeyCode.S))ChangeQuantity(-1);
        if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))Produce();
        if(Input.GetKeyDown(KeyCode.F))Collect();
    }
    static FeedKind Kind(int category)=>category==2?FeedKind.Fish:category==1?FeedKind.Livestock:FeedKind.Poultry;
    static int Category(FeedKind kind)=>kind==FeedKind.Fish?2:kind==FeedKind.Poultry?0:1;
    bool Allowed(int value)=>!Machine.HasDedicatedOutput||Kind(value)==Machine.DedicatedFeedKind;
    void CycleCategory(int direction){if(Machine.HasDedicatedOutput)return;for(int n=1;n<=3;n++){int value=(category+direction*n+6)%3;if(Allowed(value)){SelectCategory(value);return;}}}
    public void SelectCategory(int value)
    {
        value=Mathf.Clamp(value,0,2);if(!Allowed(value))return;category=value;recipePosition=0;batches=1;recipes.Clear();
        var list=Machine.Catalog?.recipes;if(list!=null)for(int i=0;i<list.Length;i++)if(list[i]!=null&&list[i].Kind==Kind(category))recipes.Add(i);
        Refresh();GameplayInput.ConsumeCurrentFrame();
    }
    public void ChangeRecipe(int direction){if(recipes.Count==0)return;recipePosition=(recipePosition+direction+recipes.Count)%recipes.Count;batches=1;Refresh();}
    public void ChangeQuantity(int delta){batches=Mathf.Clamp(batches+delta,1,99);Refresh();}
    public int Produce()
    {
        int index=SelectedRecipeIndex,count=0;string reason="Pilih resep terlebih dahulu";
        if(index>=0&&Machine.CanQueue(inventory,index,batches,out reason)&&Machine.Queue(inventory,index,batches))count=batches;
        feedback.text=count>0?$"{count} pakan mulai dibuat.":reason;Refresh();GameplayInput.ConsumeCurrentFrame();return count;
    }
    public bool Collect()
    {
        bool success=Machine.CollectFeed(inventory,Kind(category));
        feedback.text=success?"Satu pakan masuk ke tas.":"Belum ada hasil atau tas penuh.";Refresh();GameplayInput.ConsumeCurrentFrame();return success;
    }
    public void Upgrade(){feedback.text=Machine.Upgrade(inventory)?"Mesin berhasil ditingkatkan.":"Bahan atau gold tidak cukup.";Refresh();GameplayInput.ConsumeCurrentFrame();}
    public void Dispose()
    {
        if(released)return;released=true;if(Instance==this)Instance=null;Time.timeScale=previousScale;
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
        Machine?.Close();GameplayInput.ConsumeCurrentFrame();gameObject.SetActive(false);Destroy(gameObject);
    }
    void OnDisable()=>Dispose();void OnDestroy()=>Dispose();
    // ---------- The screen: kinds of feed and the work in hand on the left, the chosen feed on the cream card ----------

    const float Left=30f, Wide=690f, Top=150f, CardX=Left+Wide+70f, CardW=520f, CardH=720f;
    static readonly string[] Names={"Pakan unggas","Pakan ternak","Pakan ikan"};
    readonly MenuStage.Tile[] kinds=new MenuStage.Tile[3];
    readonly List<(MenuStage.Line line,MenuStage.Meter meter)> jobs=new();
    TMP_Text status,title,description,quantity,total,queueLabel,outputs,feedback,recipeLabel,needsLabel,upgradeLabel,note;
    Image product;
    RectTransform queueContent,needs,recipeRow;
    Button start,take,upgrade;
    string needsNow;

    void Build()
    {
        theme=GameLook.Theme(Resources.Load<FeedMakerTheme>("UI/FeedMakerTheme"));
        var safe=MenuStage.Open(gameObject,465);var sheet=MenuStage.Sheet("Feed Maker",safe,CardX+CardW+Left,1010);
        status=MenuStage.Title(sheet,"Mesin pakan",null,MainMenuIcon.Kind.Leaf,Left,46);
        int shown=0;for(int i=0;i<3;i++)
        {
            if(!Allowed(i))continue;int tab=i;
            kinds[i]=MenuStage.MakeTile(Names[i],sheet,Left+shown++*236,Top,214,()=>SelectCategory(tab),true);
        }
        // What is ready.
        outputs=MenuStage.Words(sheet,"",24,Left+2,Top+238,400,58,Color.white);take=MenuStage.GlassPill(sheet,"Ambil hasil","F",Left+Wide-240,Top+238,240,58,()=>Collect());
        // What is being made.
        queueLabel=MenuStage.Words(sheet,"",24,Left+2,Top+318,Wide,38,Color.white);
        queueContent=MenuStage.GlassList(sheet,Left-10,Top+360,Wide+26,258);
        upgradeLabel=MenuStage.Words(sheet,"",19,Left+2,Top+636,Wide-250,62,GameLook.Faint,TextAlignmentOptions.MidlineLeft,true);upgrade=MenuStage.GlassPill(sheet,"Tingkatkan",null,Left+Wide-240,Top+638,240,58,Upgrade);
        feedback=MenuStage.Words(sheet,"",22,Left,Top+CardH+20,Wide+CardW,36,GameLook.Orange);

        var card=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
        product=MenuStage.Picture(card,28,22,150);title=MenuStage.Words(card,"",30,198,32,CardW-224,42,GameLook.Brown);
        description=MenuStage.Words(card,"",18,198,80,CardW-224,92,GameLook.BrownSoft,TextAlignmentOptions.TopLeft,true);
        needsLabel=MenuStage.Words(card,"Bahan",21,30,190,140,38,GameLook.Action);
        recipeRow=ConnectStyle.Px("Recipe",card,CardW-250,186,220,46);MenuStage.Press(recipeRow,"‹",null,0,0,46,46,false,()=>ChangeRecipe(-1));MenuStage.Press(recipeRow,"›",null,174,0,46,46,false,()=>ChangeRecipe(1));
        recipeLabel=MenuStage.Words(recipeRow,"",18,48,0,124,46,GameLook.Brown,TextAlignmentOptions.Center);
        needs=MenuStage.CardList(card,26,240,CardW-44,228);
        note=MenuStage.Words(card,"",18,30,480,CardW-60,30,GameLook.BrownSoft);
        quantity=MenuStage.Stepper(card,30,526,()=>ChangeQuantity(-1),()=>ChangeQuantity(1),out _,out _);
        total=MenuStage.Words(card,"",22,240,526,CardW-270,54,GameLook.Brown,TextAlignmentOptions.MidlineRight);
        start=MenuStage.Press(card,"Buat","Enter",30,612,CardW-60,68,true,()=>Produce());
        var keys=new List<(string,string,Action)>();if(!Machine.HasDedicatedOutput)keys.Add(("A D","Jenis",null));keys.Add(("W S","Jumlah",null));keys.Add(("Esc","Tutup",Dispose));MenuStage.Hints(safe,keys.ToArray());
    }
    Sprite Look(int kind)
    {
        if(theme!=null&&theme.Product(kind)!=null)return theme.Product(kind);
        if(theme!=null&&theme.Bag(kind)!=null)return theme.Bag(kind);
        return MenuStage.Art(Machine.Catalog!=null?Machine.Catalog.Item(Kind(kind)):null);
    }
    void Refresh()
    {
        if(Machine==null||title==null)return;
        int running=0;foreach(var job in Machine.Jobs)if(job.finish>=0)running++;
        status.text=$"Lv.{Machine.Level}   ·   {(running==0?"siap dipakai":"sedang bekerja")}   ·   bahan {Machine.Inputs} / {Machine.InputCapacity}";
        for(int i=0;i<3;i++)if(kinds[i]!=null)kinds[i].Paint(Look(i),Machine.Ready(Kind(i))>0?Machine.Ready(Kind(i)).ToString():"",Names[i],i==category);
        title.text=Names[category];description.text=category==2?"Untuk ikan di kolam.":category==1?"Untuk sapi, domba, dan ternak besar lain.":"Untuk ayam, bebek, dan unggas lain.";
        MenuStage.Show(product,Look(category));
        var recipe=Recipe;var rows=new List<(Sprite,string,string,bool)>();note.text="";
        if(recipe!=null)
        {
            if(recipe.HasIngredients)foreach(var ingredient in recipe.ingredients)
            {
                if(ingredient==null)continue;int count=FeedRecipePlan.Available(inventory.slots,ingredient);long required=(long)ingredient.amount*batches;
                rows.Add((ingredient.item!=null?ingredient.item.icon:null,ingredient.DisplayName,$"{count} / {required}",count>=required));
            }
            else
            {
                var allowed=recipe.mixedInputs!=null&&recipe.mixedInputs.Length>0?recipe.mixedInputs:new[]{recipe.input};var seen=new HashSet<ItemSO>();
                foreach(var item in allowed)if(item!=null&&seen.Add(item))rows.Add((item.icon,item.itemName,$"punya {inventory.GetCount(item)}",inventory.GetCount(item)>0));
                if(rows.Count>1)note.text="Boleh pakai salah satu atau dicampur.";
            }
            double hours=recipe.hours/new[]{1d,1.25d,1.6d,2d}[Machine.Level-1];
            total.text=$"Jadi {recipe.outputCount*batches}   ·   {Duration(hours)}";start.interactable=Machine.CanQueue(inventory,SelectedRecipeIndex,batches,out string reason);
            if(!start.interactable&&note.text=="")note.text=reason;
        }
        else {total.text="";start.interactable=false;note.text="Resepnya belum ada.";}
        recipeLabel.text=$"Resep {recipePosition+1} / {recipes.Count}";recipeRow.gameObject.SetActive(recipes.Count>1);needsLabel.gameObject.SetActive(rows.Count>0);
        // The rows are only made again when something in them changed: this runs four times a second.
        string key=string.Join("|",rows);if(key!=needsNow){needsNow=key;MenuStage.Needs(needs,rows);}
        quantity.text=batches.ToString();
        queueLabel.text=Machine.Jobs.Count==0?"Belum ada yang dibuat":$"Sedang dibuat   {Machine.Jobs.Count}";
        while(jobs.Count<Machine.Jobs.Count)
        {
            var line=MenuStage.MakeLine(queueContent,"Job "+jobs.Count,10,jobs.Count*84,Wide,76,null,true);jobs.Add((line,MenuStage.MakeMeter(line.rect,Wide-256,48,230,10,GameLook.Good)));
        }
        for(int i=0;i<jobs.Count;i++)
        {
            bool on=i<Machine.Jobs.Count;jobs[i].line.rect.gameObject.SetActive(on);if(!on)continue;var job=Machine.Jobs[i];var (line,meter)=jobs[i];
            MenuStage.Show(line.picture,Look(Category(job.Kind)));line.title.text=$"{Names[Category(job.Kind)]} ×{job.output}";line.note.text=job.finish<0?"Menunggu giliran":"Dikerjakan mesin";line.side.text=job.finish<0?"":Duration(Math.Max(0,job.finish-Machine.CurrentGameHour));line.Paint(false,job.finish<0);
            meter.root.gameObject.SetActive(job.finish>=0);meter.Set(job.finish<0?0:(float)(1-(job.finish-Machine.CurrentGameHour)/job.hours));
        }
        queueContent.sizeDelta=new(queueContent.sizeDelta.x,Machine.Jobs.Count*84);
        int done=Machine.Ready(Kind(category));outputs.text=$"Siap diambil {done}   <size=80%><color=#CCBEB3>gudang mesin {Machine.Output} / {Machine.OutputCapacity}</color></size>";take.interactable=done>0;
        bool top=Machine.Level>=4;upgrade.gameObject.SetActive(!top);upgradeLabel.text=top?"Mesin sudah level tertinggi.":$"Lv.{Machine.Level+1} butuh {Machine.Level*5} {Machine.Catalog?.upgradeWood?.itemName}, {Machine.Level*3} {Machine.Catalog?.upgradeStone?.itemName}, dan {Machine.Level*100} G";
    }
    static string Duration(double hours){int minutes=(int)Math.Ceiling(hours*60);return minutes>=60?minutes%60==0?$"{minutes/60} jam":$"{minutes/60} jam {minutes%60} mnt":$"{minutes} menit";}
}
