using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shop-only presentation; custom artwork continues to take priority.</summary>
public static class ShopPresentation
{
 const int Across=6,Down=4;const float Cell=160f,Space=16f,Left=30f,Top=196f,CardX=Left+Across*(Cell+Space)-Space+66f,CardW=430f,CardH=Down*(Cell+Space)-Space;
 public static Transform ContentRoot(ShopFront f)=>f.uiRoot.GetComponentInChildren<MenuSheet>(true)?.transform??f.uiRoot.GetComponentInChildren<SafeAreaFitter>(true)?.transform??f.uiRoot.transform;
 static RectTransform Put(Component part,Transform parent,float x,float y,float w,float h)
 {
  if(part==null)return null;
  var r=(RectTransform)part.transform;r.SetParent(parent,false);r.localScale=Vector3.one;r.localRotation=Quaternion.identity;
  r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);r.gameObject.SetActive(true);return r;
 }
 static void Write(TMP_Text text,Transform parent,float size,float x,float y,float w,float h,Color color,TextAlignmentOptions align,bool lines=false)
 {
  if(text==null)return;
  Put(text,parent,x,y,w,h);text.font=GameLook.Font;text.fontStyle=FontStyles.Normal;text.color=color;text.alignment=align;text.raycastTarget=false;
  text.enableAutoSizing=true;text.fontSize=text.fontSizeMax=size;text.fontSizeMin=Mathf.Max(11,size*.72f);
  text.textWrappingMode=lines?TextWrappingModes.Normal:TextWrappingModes.NoWrap;text.overflowMode=TextOverflowModes.Ellipsis;
 }
 /// <summary>The same look as the chests: goods as tiles, the chosen one on the cream card. The parts drawn in the scene are used again, in new places; only while playing.</summary>
 static void Stage(ShopFront f)
 {
  var safe=f.uiRoot.GetComponentInChildren<SafeAreaFitter>(true)?.transform??f.uiRoot.transform;
  var canvas=f.uiRoot.GetComponentInChildren<Canvas>(true).transform;
  var old=new List<Transform>();foreach(Transform child in safe)old.Add(child);
  MenuStage.Behind(canvas);
  var sheet=MenuStage.Sheet("Shop",safe,CardX+CardW+Left,1010);
  // Name, money, categories.
  GameplayHUDStyle.Icon(ConnectStyle.Px("Shop Icon",sheet,Left,40,48,48),MainMenuIcon.Kind.Store,GameLook.Orange,Vector2.zero,Vector2.one);
  Write(f.title,sheet,42,Left+66,34,620,60,Color.white,TextAlignmentOptions.MidlineLeft);
  var coin=ConnectStyle.Px("Coin",sheet,CardX+CardW-36,46,36,36).gameObject.AddComponent<Image>();coin.sprite=GameplayHUDStyle.CozyIcon("Coin");coin.preserveAspect=true;coin.raycastTarget=false;
  Write(f.gold,sheet,32,CardX,38,CardW-46,52,Color.white,TextAlignmentOptions.MidlineRight);
  var row=MenuStage.Row("Categories",sheet,Left,112,CardX-Left-40,52,12,TextAnchor.MiddleLeft);
  foreach(var tab in f.tabs)
  {
   Put(tab,row,0,0,140,52);var label=tab.GetComponentInChildren<TMP_Text>(true);int n=f.tabs.IndexOf(tab);
   if(label==null)continue;
   Write(label,tab.transform,22,0,0,140,52,GameLook.Cream,TextAlignmentOptions.Center);
   var r=label.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
   string words=f.catalog!=null&&n<f.catalog.tabs.Count?f.catalog.tabs[n].title:label.text;
   MenuStage.Size(tab,Mathf.Clamp(words.Length*12.5f+48f,104f,330f),52);
  }
  // Goods.
  while(f.cards.Count>0&&f.cards.Count<Across*Down)
  {
   var card=Object.Instantiate(f.cards[0],f.cards[0].transform.parent,false);card.onClick=new Button.ButtonClickedEvent();card.name=$"ProductCard_{f.cards.Count+1:00}";
   f.cards.Add(card);f.cardImages.Add(card.transform.Find(f.cardImages[0].name).GetComponent<Image>());f.cardLabels.Add(card.transform.Find(f.cardLabels[0].name).GetComponent<TMP_Text>());
  }
  for(int i=0;i<f.cards.Count;i++)
  {
   var r=Put(f.cards[i],sheet,Left+i%Across*(Cell+Space),Top+i/Across*(Cell+Space),Cell,Cell);r.pivot=new Vector2(.5f,.5f);r.anchoredPosition+=new Vector2(Cell*.5f,-Cell*.5f);
   Put(f.cardImages[i],r,30,14,100,100);MenuStage.Middle(f.cardImages[i]);Write(f.cardLabels[i],r,20,8,118,Cell-16,34,GameLook.Cream,TextAlignmentOptions.Center);
   var marker=r.Find("SelectionMarker");if(marker!=null)marker.gameObject.SetActive(false);
  }
  Put(f.previousButton,sheet,CardX-166,Top+CardH+18,52,52);Put(f.nextButton,sheet,CardX-102,Top+CardH+18,52,52);
  Write(f.feedback,sheet,22,Left,Top+CardH+22,CardX-Left-190,44,GameLook.Orange,TextAlignmentOptions.MidlineLeft);
  // The card.
  var paper=MenuStage.Card(sheet,CardX,Top,CardW,CardH);
  Put(f.heroImage,paper,(CardW-170)*.5f,18,170,170);if(f.heroImage!=null)MenuStage.Middle(f.heroImage);
  Write(f.productName,paper,31,26,196,CardW-52,42,GameLook.Brown,TextAlignmentOptions.Center);
  Write(f.description,paper,18,30,242,CardW-60,132,GameLook.BrownSoft,TextAlignmentOptions.Top,true);
  Write(f.capacity,paper,18,24,380,CardW-48,30,GameLook.BrownSoft,TextAlignmentOptions.Center);
  Put(f.minusButton,paper,30,424,54,54);Write(f.quantityText,paper,30,88,424,70,54,GameLook.Brown,TextAlignmentOptions.Center);Put(f.plusButton,paper,162,424,54,54);
  Write(f.unitPrice,paper,19,226,424,CardW-256,54,GameLook.BrownSoft,TextAlignmentOptions.MidlineRight);
  Write(f.totalPrice,paper,31,24,490,CardW-48,46,GameLook.Action,TextAlignmentOptions.Center);
  Put(f.buyButton,paper,30,546,CardW-60,66);
  Write(f.balance,paper,18,24,618,CardW-48,28,GameLook.BrownSoft,TextAlignmentOptions.Center);
  Write(ConnectStyle.Label("Availability",paper,"",16,0,0,10,10),paper,16,20,644,CardW-40,26,new Color(.76f,.27f,.19f),TextAlignmentOptions.Center);
  foreach(var (button,main) in new[]{(f.minusButton,false),(f.plusButton,false),(f.buyButton,true)})
  {
   if(button==null)continue;MenuStage.Dress(button,main);var label=button.GetComponentInChildren<TMP_Text>(true);if(label==null)continue;
   Write(label,button.transform,main?26:30,0,0,10,10,main?Color.white:GameLook.Brown,TextAlignmentOptions.Center);
   label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
  }
  // What the new places have no use for.
  foreach(var child in old)if(child!=null&&child.parent==safe&&(f.background==null||child!=f.background.transform))child.gameObject.SetActive(false);
  MenuStage.Hints(safe,("A D","Pilih",null),("W S","Jenis",null),("Enter","Beli",()=>f.Purchase()),("Esc","Tutup",f.Close));
 }
 public static readonly Color Quiet=new(1f,.965f,.91f,.14f);
 public static TMP_Text Availability(ShopFront f)
 {
  foreach(var text in f.uiRoot.GetComponentsInChildren<TMP_Text>(true))if(text.name=="Availability")return text;
  return null;
 }
 public static void PlaceLinked(Button button)
 {
  Put(button,button.transform.parent,CardX-330,40,290,52);var image=button.GetComponent<Image>();image.sprite=RoundSprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=2f;image.color=Quiet;
  var label=button.GetComponentInChildren<TMP_Text>(true);if(label!=null){label.color=GameLook.Cream;label.font=GameLook.Font;}
 }
 /// <summary>Rounder corners than <see cref="PanelSprite"/>, for the tiles and buttons here.</summary>
 static Sprite round;
 public static Sprite RoundSprite
 {
  get
  {
   if(round!=null)return round;
   const int size=128;const float radius=46;
   var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
   var pixels=new Color[size*size];
   for(int y=0;y<size;y++)for(int x=0;x<size;x++)
   {float dx=Mathf.Max(radius-x,x-(size-1-radius));float dy=Mathf.Max(radius-y,y-(size-1-radius));float d=new Vector2(Mathf.Max(0,dx),Mathf.Max(0,dy)).magnitude;pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(radius-d));}
   texture.SetPixels(pixels);texture.Apply();round=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(48,48,48,48));round.hideFlags=HideFlags.HideAndDontSave;return round;
  }
 }
 static Sprite panel;
 static readonly Dictionary<string,Sprite> thumbnails=new();
 public static Sprite PanelSprite
 {
  get
  {
   if(panel!=null)return panel;
   const int size=64;const float radius=14;
   var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
   var pixels=new Color[size*size];
   for(int y=0;y<size;y++)for(int x=0;x<size;x++)
   {float dx=Mathf.Max(radius-x,x-(size-1-radius));float dy=Mathf.Max(radius-y,y-(size-1-radius));float d=new Vector2(Mathf.Max(0,dx),Mathf.Max(0,dy)).magnitude;pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(radius-d));}
   texture.SetPixels(pixels);texture.Apply();panel=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(16,16,16,16));panel.hideFlags=HideFlags.HideAndDontSave;return panel;
  }
 }
 public static Sprite Thumbnail(ShopFrontProduct product)
 {
  string key=product.Name.Replace(" ","_");
  if(!thumbnails.TryGetValue(key,out var sprite)){sprite=Resources.Load<Sprite>("UI/ShopProducts/"+key);if(sprite!=null)thumbnails[key]=sprite;}
  return sprite;
 }
 static void Place(Component c,float x,float y,float w,float h){if(c==null)return;var r=c.transform as RectTransform;r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x+w,y+h);r.offsetMin=r.offsetMax=Vector2.zero;}
 static void Surface(Image image){if(image==null)return;image.sprite=PanelSprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=2f;var shadow=image.GetComponent<Shadow>()??image.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.20f);shadow.effectDistance=new Vector2(0,-4);}
 public static void Layout(ShopFront f)
 {
  Place(f.detailSurface,.05f,.425f,.64f,.405f);Place(f.heroImage,.075f,.475f,.22f,.30f);Place(f.productName,.32f,.70f,.34f,.06f);Place(f.description,.32f,.50f,.34f,.16f);
  Place(f.transactionSurface,.735f,.12f,.24f,.71f);
  Place(f.minusButton,.85f,.665f,.035f,.05f);Place(f.quantityText,.89f,.665f,.035f,.05f);Place(f.plusButton,.93f,.665f,.035f,.05f);
  Place(f.unitPrice,.755f,.605f,.20f,.035f);Place(f.totalPrice,.755f,.545f,.20f,.05f);Place(f.capacity,.755f,.46f,.20f,.05f);Place(f.buyButton,.755f,.35f,.20f,.063f);Place(f.balance,.755f,.295f,.20f,.04f);
  var safe=ContentRoot(f);Place(safe.Find("QuantityLabel"),.755f,.665f,.09f,.05f);Place(safe.Find("PurchaseHeading"),.755f,.745f,.20f,.055f);
 }
 public static void Apply(ShopFront f)
 {
  if(f.uiRoot==null)return;
  HudCover.Put(f.uiRoot);
  // The supermarket has an additional farming-supplies category. Older authored
  // storefronts have five buttons; extend them before ShopFront binds callbacks.
  if(f.catalog!=null&&f.catalog.kind==ShopKind.Minimarket&&f.tabs.Count>0)
  {
   while(f.tabs.Count<f.catalog.tabs.Count)
   {
    var template=f.tabs[0];var tab=Object.Instantiate(template,template.transform.parent,false);
    tab.name=$"Category_{f.tabs.Count+1}_Editable";tab.onClick=new Button.ButtonClickedEvent();f.tabs.Add(tab);
   }
  }
  if(Application.isPlaying){Stage(f);return;}
  Surface(f.headerSurface);Surface(f.detailSurface);Surface(f.transactionSurface);
  foreach(var button in f.uiRoot.GetComponentsInChildren<Button>(true))
  {Surface(button.GetComponent<Image>());button.GetComponent<Image>().color=GameLook.Tile;var colors=button.colors;colors.highlightedColor=new Color(1.12f,1.12f,1.12f,1);colors.pressedColor=new Color(.82f,.82f,.82f,1);colors.disabledColor=new Color(.65f,.65f,.65f,.65f);button.colors=colors;}
  foreach(var label in f.uiRoot.GetComponentsInChildren<TMP_Text>(true))label.color=GameLook.Cream;
  f.totalPrice.color=CommerceUIStyle.Gold;f.balance.color=CommerceUIStyle.Muted;f.capacity.color=CommerceUIStyle.Muted;
  f.description.fontSize=23;f.description.fontSizeMin=20;f.description.textWrappingMode=TextWrappingModes.Normal;
  f.title.fontStyle=FontStyles.Bold;f.title.fontSize=29;f.productName.fontStyle=FontStyles.Bold;f.productName.fontSize=40;
  var safe=ContentRoot(f);
  var footer=safe.Find("FooterPanel")?.GetComponent<Image>();if(footer!=null)footer.color=Color.clear;
  if(safe.Find("Availability") == null)CommerceUIStyle.Label("Availability",safe,"",19,.755f,.17f,.20f,.09f).color=CommerceUIStyle.Muted;
  var availability=safe.Find("Availability")?.GetComponent<TMP_Text>();
  if(availability!=null)availability.textWrappingMode=TextWrappingModes.Normal;
  for(int i=0;i<f.tabs.Count;i++)
  {
   var tab=f.tabs[i];
   var label=tab.GetComponentInChildren<TMP_Text>();
   if(label==null)continue;
   label.textWrappingMode=TextWrappingModes.NoWrap;
   label.fontSize=label.fontSizeMax=22;
   if(f.catalog?.kind==ShopKind.Crops&&i<f.catalog.tabs.Count)
   {
    label.text=f.catalog.tabs[i].title;
    label.enableAutoSizing=true;
    label.fontSizeMin=14;
   }
   else if(label.text.Length>10)
   {var r=(RectTransform)tab.transform;r.anchorMax=new Vector2(Mathf.Max(r.anchorMax.x,r.anchorMin.x+.09f),r.anchorMax.y);}
  }
  if(f.catalog!=null&&f.catalog.kind==ShopKind.Minimarket)
  {
   int count=Mathf.Min(f.tabs.Count,f.catalog.tabs.Count);float units=0;
   for(int i=0;i<count;i++)units+=f.catalog.tabs[i].title=="Perlengkapan Pertanian"?2.5f:1;
   float x=.05f,unit=(.64f-Mathf.Max(0,count-1)*.006f)/Mathf.Max(1,units);
   for(int i=0;i<count;i++)
   {
    float width=unit*(f.catalog.tabs[i].title=="Perlengkapan Pertanian"?2.5f:1);
    Place(f.tabs[i],x,.84f,width,.045f);x+=width+.006f;
    var label=f.tabs[i].GetComponentInChildren<TMP_Text>();
    if(label!=null){label.text=f.catalog.tabs[i].title;label.enableAutoSizing=true;label.fontSizeMin=14;label.fontSizeMax=22;}
   }
  }
  foreach(var card in f.cards)if(card.transform.Find("SelectionMarker")==null)CommerceUIStyle.Panel("SelectionMarker",card.transform,.12f,.005f,.76f,.012f,CommerceUIStyle.Sage);
  if(safe.Find("Shop_Subtitle") == null)
  {
   GameplayHUDStyle.Text("Shop_Subtitle",safe,"Pilih barang, lalu beli atau jual",17,new Vector2(.095f,.885f),new Vector2(.38f,.911f)).color=new Color(.809f, .714f, .670f);
   GameplayHUDStyle.Text("CatalogHeading",safe,"Pilih barang",19,new Vector2(.06f,.365f),new Vector2(.30f,.393f)).fontStyle=FontStyles.Bold;
   GameplayHUDStyle.Text("PurchaseHeading",safe,"Pesananmu",21,new Vector2(.755f,.745f),new Vector2(.95f,.8f)).fontStyle=FontStyles.Bold;
   GameplayHUDStyle.Icon(safe,MainMenuIcon.Kind.Coin,new Color(.88f,.72f,.34f),new Vector2(.825f,.918f),new Vector2(.847f,.95f));
  }
  GameplayHUDStyle.ApplyHierarchy(f.uiRoot);
 }
}
