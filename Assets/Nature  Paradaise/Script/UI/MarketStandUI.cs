using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared typography and surfaces for commerce screens, independent of artwork.</summary>
public static class CommerceUIStyle
{
 public static readonly Color Ink=GameplayHUDStyle.Modal, Surface=new(.234f, .206f, .193f,.95f), Card=GameplayHUDStyle.Card;
 public static readonly Color TextColor=GameplayHUDStyle.TextColor, Muted=GameplayHUDStyle.Muted, Gold=new(.94f,.75f,.38f), Sage=new(.38f,.54f,.43f);
 public static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)=>GameplayHUDStyle.Rect(name,parent,new Vector2(x,y),new Vector2(x+w,y+h));
 public static Image Panel(string name,Transform parent,float x,float y,float w,float h,Color color)
 {var r=Rect(name,parent,x,y,w,h);var image=GameplayHUDStyle.Surface(r,color,10);image.borderColor=new Color(.786f, .693f, .651f,.16f);image.borderWidth=1;return image;}
 public static TMP_Text Label(string name,Transform parent,string value,float size,float x,float y,float w,float h,bool bold=false)
 {var t=GameplayHUDStyle.Text(name,parent,value,size,new Vector2(x,y),new Vector2(x+w,y+h));t.color=TextColor;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;return t;}
 public static Button Button(string name,Transform parent,string value,float x,float y,float w,float h,bool primary=false)
 {var image=Panel(name,parent,x,y,w,h,primary?Sage:Card);image.raycastTarget=true;var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;b.navigation=new Navigation{mode=Navigation.Mode.None};var colors=b.colors;colors.highlightedColor=new Color(1.12f,1.12f,1.12f);colors.pressedColor=new Color(.29f, .22f, .17f);colors.disabledColor=new Color(.643f, .567f, .532f,.55f);b.colors=colors;GameplayHUDStyle.ButtonStates(b);Label("Label",image.transform,value,21,.06f,.08f,.88f,.84f,true).alignment=TextAlignmentOptions.Center;return b;}
 public static Image ImageSlot(string name,Transform parent,float x,float y,float w,float h)
 {var image=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();image.raycastTarget=false;image.preserveAspect=true;image.color=Color.clear;return image;}
 public static void Selection(Button button,bool selected)
 {var image=button.GetComponent<MainMenuRoundedImage>();image.color=selected?new Color(.369f, .326f, .306f,.98f):Card;image.borderColor=selected?new Color(.887f, .782f, .734f,.9f):new Color(.786f, .693f, .651f,.16f);image.borderWidth=selected?1.5f:1;image.SetVerticesDirty();}
 public static void Icon(Image image,ItemSO item)
 {ConnectStyle.SetItemArt(image,item);}
}

public sealed class MarketStandUI:MonoBehaviour
{
 // What is on the stand on the left, what the bag has beside it, the chosen thing on the cream card.
 const int Across=5,Down=6;const float Cell=88f,Gap=12f,Side=Across*(Cell+Gap)-Gap,Left=30f,BagX=Left+Side+74f,CardX=BagX+Side+64f,Top=206f,CardW=400f,CardH=Down*(Cell+Gap)-Gap;
 MarketStand stand;GameObject root;TMP_Text status,revenue,stock,bagHead,standHead,title,detail,price,amount,interest,notice;Image hero;RectTransform stars,bagContent,standContent;ScrollRect bagScroll,standScroll;
 readonly List<int> inventorySlots=new();readonly List<MenuStage.Tile> bagTiles=new(),standTiles=new();
 Button deposit,withdraw,increase,decrease;bool listingFocus;int bagIndex,listingIndex,quantity=1;float nextRefresh;
 public void Show(MarketStand value){stand=value;if(root==null)Build();root.SetActive(true);bagIndex=listingIndex=0;listingFocus=false;quantity=1;Refresh();}
 public void Hide(){if(root!=null)root.SetActive(false);}
 void OnDestroy(){if(root!=null)Destroy(root);}
 void Update()
 {
  if(root==null||!root.activeSelf)return;
  int step=Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.UpArrow)?-Across:Input.GetKeyDown(KeyCode.S)||Input.GetKeyDown(KeyCode.DownArrow)?Across:Input.GetKeyDown(KeyCode.A)||Input.GetKeyDown(KeyCode.LeftArrow)?-1:Input.GetKeyDown(KeyCode.D)||Input.GetKeyDown(KeyCode.RightArrow)?1:0;
  if(step!=0)Move(step);
  if(Input.GetKeyDown(KeyCode.Tab)){listingFocus=!listingFocus;quantity=1;Refresh();}
  if(Input.GetKeyDown(KeyCode.Return)&&deposit.interactable)Deposit();
  if(Input.GetKeyDown(KeyCode.R)&&withdraw.interactable)Withdraw();
  if(Input.GetKeyDown(KeyCode.Equals)||Input.GetKeyDown(KeyCode.KeypadPlus)){quantity++;Refresh();}
  if(Input.GetKeyDown(KeyCode.Minus)||Input.GetKeyDown(KeyCode.KeypadMinus)){quantity=Mathf.Max(1,quantity-1);Refresh();}
  if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.2f;Refresh();}
 }
 void Move(int step)
 {
  int count=listingFocus?stand.Listings.Count:inventorySlots.Count,next=(listingFocus?listingIndex:bagIndex)+step;if(next<0||next>=count)return;
  if(listingFocus)listingIndex=next;else bagIndex=next;quantity=1;MenuStage.Reveal(listingFocus?standScroll:bagScroll,next,Across,Cell,Gap);Refresh();
 }
 void Pick(bool listing,int index){if(index>=(listing?stand.Listings.Count:inventorySlots.Count))return;listingFocus=listing;if(listing)listingIndex=index;else bagIndex=index;quantity=1;Refresh();}
 void Build()
 {
  root=new GameObject("MarketStand_UI",typeof(RectTransform));root.SetActive(false);root.transform.SetParent(transform,false);
  var safe=MenuStage.Open(root,660);var sheet=MenuStage.Sheet("Stand",safe,CardX+CardW+Left,1010);
  status=MenuStage.Title(sheet,"Lapak",null,MainMenuIcon.Kind.Store,Left,46);
  revenue=MenuStage.Price(sheet,CardX-100,56,CardW+100,44,29,Color.white,TextAnchor.MiddleRight);
  standHead=MenuStage.Words(sheet,"Dipajang",25,Left+2,Top-54,Side*.5f,38,Color.white);stock=MenuStage.Words(sheet,"",21,Left+Side*.5f,Top-54,Side*.5f-2,38,GameLook.Faint,TextAlignmentOptions.MidlineRight);
  bagHead=MenuStage.Words(sheet,"Barang di tas",25,BagX+2,Top-54,Side,38,Color.white);
  standContent=MenuStage.Field("On The Stand",sheet,Left,Top,Across,Down,Cell,Gap,out standScroll);bagContent=MenuStage.Field("In The Bag",sheet,BagX,Top,Across,Down,Cell,Gap,out bagScroll);
  var card=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
  hero=MenuStage.Picture(card,(CardW-170)*.5f,20,170);title=MenuStage.Words(card,"",29,26,198,CardW-52,40,GameLook.Brown,TextAlignmentOptions.Center);stars=ConnectStyle.Px("Stars",card,0,244,0,20);
  price=MenuStage.Price(card,20,272,CardW-40,40,27,GameLook.Action,TextAnchor.MiddleCenter);detail=MenuStage.Words(card,"",18,28,318,CardW-56,88,GameLook.BrownSoft,TextAlignmentOptions.Top,true);
  amount=MenuStage.Stepper(card,34,418,()=>{quantity=Mathf.Max(1,quantity-1);Refresh();},()=>{quantity++;Refresh();},out decrease,out increase);
  MenuStage.Press(card,"Semua",null,244,418,122,54,false,()=>{quantity=99999;Refresh();},21);
  deposit=MenuStage.Press(card,"Pajang","Enter",30,498,CardW-60,66,true,Deposit);withdraw=MenuStage.Press(card,"Ambil","R",30,498,CardW-60,66,true,Withdraw);
  notice=MenuStage.Words(sheet,"",22,Left,Top+CardH+24,CardX+CardW-Left,36,GameLook.Orange);interest=MenuStage.Words(sheet,"",20,Left,Top+CardH+62,CardX+CardW-Left,34,GameLook.Faint);
  MenuStage.Hints(safe,("WASD","Pilih",null),("Tab","Ganti sisi",null),("Esc","Tutup",()=>stand.ClosePanel()));
 }
 void Deposit(){if(bagIndex<inventorySlots.Count)stand.TryDepositFromSlot(inventorySlots[bagIndex],quantity);Refresh();GameplayInput.ConsumeCurrentFrame();}
 void Withdraw(){if(listingIndex<stand.Listings.Count)stand.TryWithdraw(listingIndex,Mathf.Min(quantity,stand.Listings[listingIndex].count));Refresh();GameplayInput.ConsumeCurrentFrame();}
 void Paint(bool listing,List<MenuStage.Tile> tiles,RectTransform content,int used,int room)
 {
  while(tiles.Count<room){int n=tiles.Count;var spot=MenuStage.Spot(n,Across,Cell,Gap);tiles.Add(MenuStage.MakeTile((listing?"Listing ":"Bag ")+n,content,spot.x,spot.y,Cell,()=>Pick(listing,n)));}
  for(int i=0;i<tiles.Count;i++)
  {
   tiles[i].rect.gameObject.SetActive(i<room);if(i>=room)continue;ItemSO item=null;int count=0;
   if(i<used){if(listing){var l=stand.Listings[i];item=l.item;count=l.count;}else{var s=stand.PlayerInventory.GetSlot(inventorySlots[i]);item=s.item;count=s.count;}}
   tiles[i].Paint(item!=null?item.icon:null,count>1?count.ToString():"",item!=null?item.itemName:"",item!=null&&listing==listingFocus&&i==(listing?listingIndex:bagIndex));
  }
  MenuStage.Tall(content,room,Across,Cell,Gap);
 }
 void Refresh()
 {
  inventorySlots.Clear();var inv=stand.PlayerInventory;
  if(inv!=null)for(int i=0;i<inv.slots.Count;i++){var s=inv.GetSlot(i);if(s?.item!=null&&s.count>0&&s.item.CanSellAtMarket)inventorySlots.Add(i);}
  bagIndex=Mathf.Clamp(bagIndex,0,Mathf.Max(0,inventorySlots.Count-1));listingIndex=Mathf.Clamp(listingIndex,0,Mathf.Max(0,stand.Listings.Count-1));
  var selected=inventorySlots.Count>0?inv.GetSlot(inventorySlots[bagIndex]):null;var listing=stand.Listings.Count>0?stand.Listings[listingIndex]:null;
  var item=listingFocus?listing?.item:selected?.item;int most=listingFocus?listing?.count??0:selected?.count??0,quality=item==null?0:listingFocus?listing.qualityStars:selected.qualityStars;quantity=Mathf.Clamp(quantity,1,Mathf.Max(1,most));
  decrease.interactable=quantity>1;increase.interactable=quantity<most;amount.text=quantity.ToString();
  status.text=stand.OpeningHoursLabel;revenue.text=$"{stand.LifetimeRevenue.ToString("N0",Indonesian)} G didapat";stock.text=$"{stand.Listings.Count} / {stand.ListingCapacity}";
  standHead.color=listingFocus?Color.white:GameLook.Faint;bagHead.color=listingFocus?GameLook.Faint:Color.white;
  Paint(true,standTiles,standContent,stand.Listings.Count,Mathf.Max(stand.ListingCapacity,stand.Listings.Count));Paint(false,bagTiles,bagContent,inventorySlots.Count,Mathf.Max(Across*Down,inventorySlots.Count));
  MenuStage.Show(hero,MenuStage.Art(item));title.text=item!=null?item.itemName:"Pilih barang";detail.text=item!=null?item.inventoryDescription:listingFocus?"Belum ada yang dipajang.":"Tidak ada barang yang bisa dijual di tas.";
  MenuStage.Stars(stars,quality,20,GameLook.Action);stars.anchoredPosition=new Vector2((CardW-5*21f)*.5f,stars.anchoredPosition.y);
  price.transform.parent.gameObject.SetActive(item!=null);if(item!=null)price.text=$"{(listingFocus?listing.UnitPrice:item.GetMarketSellPrice(selected.qualityStars,selected.fishSizeCm)).ToString("N0",Indonesian)} G";
  deposit.gameObject.SetActive(!listingFocus);withdraw.gameObject.SetActive(listingFocus);
  deposit.interactable=!listingFocus&&selected!=null&&stand.CanDepositFromSlot(inventorySlots[bagIndex]);
  withdraw.interactable=stand.CanTrade&&listingFocus&&listing!=null&&inv!=null&&inv.CanAdd(listing.item,Mathf.Min(quantity,listing.count),listing.qualityStars,listing.fishSizeCm);
  interest.text=$"Peluang ada pembeli {stand.CurrentBuyerChance:P0} tiap jam. Uangnya masuk sendiri.";
  notice.text=listingFocus?(listing!=null&&!withdraw.interactable?"Tas penuh.":""):!string.IsNullOrEmpty(stand.Feedback)?stand.Feedback:selected!=null&&!deposit.interactable?"Lapak penuh. Ambil barang dulu.":"";
 }
 static readonly System.Globalization.CultureInfo Indonesian=System.Globalization.CultureInfo.GetCultureInfo("id-ID");
}
