using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class StorageChestUI
{
    int fridgeFilter;
    TMP_Text fridgeKind;
    readonly List<int> fridgeBagIndices=new(), fridgeStoredIndices=new();
    readonly List<MenuStage.Round> fridgeTabs=new();
    public void SetFridgeFilter(int category)
    {
        if(Fridge==null||dragGhost!=null)return;
        fridgeFilter=Mathf.Clamp(category,0,4);quantity=1;
        RefreshFridgeIndices();bagContent.anchoredPosition=chestContent.anchoredPosition=Vector2.zero;dirty=true;
    }
    bool MatchesFridge(ItemSO item)
    {
        if(fridgeFilter==0)return true;
        if(item==null)return false;
        return fridgeFilter switch
        {
            1=>item.refrigeratorCategory is RefrigeratorCategory.Crop or RefrigeratorCategory.Fruit,
            2=>item.refrigeratorCategory==RefrigeratorCategory.Fish,
            3=>item.refrigeratorCategory==RefrigeratorCategory.AnimalProduct,
            4=>item.refrigeratorCategory is RefrigeratorCategory.CookedFood or RefrigeratorCategory.Drink or RefrigeratorCategory.Ingredient || item.foodPreparation==FoodPreparation.ReadyToEat,
            _=>true
        };
    }
    void RefreshFridgeIndices()
    {
        fridgeBagIndices.Clear();fridgeStoredIndices.Clear();
        for(int i=0;i<inventory.Capacity;i++)if(MatchesFridge(inventory.GetSlot(i)?.item))fridgeBagIndices.Add(i);
        for(int i=0;i<StorageCapacity;i++)if(MatchesFridge(Stored(i)?.item))fridgeStoredIndices.Add(i);
        if(!fridgeBagIndices.Contains(bagIndex))bagIndex=fridgeBagIndices.Count>0?fridgeBagIndices[0]:-1;
        if(!fridgeStoredIndices.Contains(chestIndex))chestIndex=fridgeStoredIndices.Count>0?fridgeStoredIndices[0]:-1;
        for(int i=0;i<fridgeTabs.Count;i++)fridgeTabs[i].Paint(i==fridgeFilter);
        fridgeKind.text=FridgeKinds[fridgeFilter].name;
    }
    void NavigateSlots(int delta)
    {
        if(Fridge==null){Select(storageSelected,(storageSelected?chestIndex:bagIndex)+delta);return;}
        var indices=storageSelected?fridgeStoredIndices:fridgeBagIndices;
        if(indices.Count==0)return;
        int position=Mathf.Max(0,indices.IndexOf(storageSelected?chestIndex:bagIndex));
        Select(storageSelected,indices[Mathf.Clamp(position+delta,0,indices.Count-1)]);
    }
    public void SortFridge(){if(Fridge==null)return;EndDrag();RefrigeratorService.Sort();dirty=true;GameplayInput.ConsumeCurrentFrame();}
    static readonly (string name,string file,MainMenuIcon.Kind icon)[] FridgeKinds=
    {
        ("Semua","kat_semua",MainMenuIcon.Kind.Grid),("Sayuran","kat_panen",MainMenuIcon.Kind.Leaf),("Ikan","kat_ikan",MainMenuIcon.Kind.Fish),("Produk hewan","kat_ternak",MainMenuIcon.Kind.Horse),("Masakan",null,MainMenuIcon.Kind.Fire),
    };
    void BuildFridgeTabs(RectTransform sheet)
    {
        for(int i=0;i<FridgeKinds.Length;i++){int kind=i;fridgeTabs.Add(MenuStage.MakeRound(sheet,FridgeKinds[i].name,FridgeKinds[i].file,FridgeKinds[i].icon,BagX+32+i*80,76,64,()=>SetFridgeFilter(kind)));}
        fridgeKind=MenuStage.Words(sheet,"",25,BagX+32+FridgeKinds.Length*80-20,56,300,40,GameLook.Orange);
    }
}
