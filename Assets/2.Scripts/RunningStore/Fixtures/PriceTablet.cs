using System.Collections.Generic;
using Oisiku;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Oisiku.Boxes
{
    [DisallowMultipleComponent]
    public sealed class PriceTablet : MonoBehaviour
    {
        // Tablet은 주문·가격·재료·가구·직원 관리에 사용하는 실제 게임 UI다.
        // 새 HUD와 충돌하지 않도록 기본은 닫힌 상태로 두고, Tab 입력으로만 연다.
        static readonly bool LegacyTabletDisabled=false;
        public TakeoutCounter counter;
        public BoxInput player;
        readonly List<string> ids=new List<string>();
        readonly BoxGrade[] grades={BoxGrade.S,BoxGrade.A,BoxGrade.B,BoxGrade.C};
        public ShopLayout layout;
        public ShopStaff staff;
        // 추가: 과제B — UI 텍스트는 UITextTable(엑셀→JSON)에서 조회한다. 키 없으면 키 그대로 표시.
        static UITextTable _uiText;
        static string T(string key)
        {
            if(_uiText==null)
            {
                TableManager.Instance.EnsureTable<UITextTable>();
                _uiText=TableManager.Instance.GetTable<UITextTable>();
            }
            return _uiText!=null?_uiText.Get(key):key;
        }
        string[] tabs=>new[]{T("Tablet.Tab.Prices"),T("Tablet.Tab.Supply"),T("Tablet.Tab.Furniture"),T("Tablet.Tab.Expansion"),T("Tablet.Tab.Staff")};
        int tab;
        int index;
        public bool IsOpen => shown;
        bool shown;
        StorePricing Prices=>counter.pricing;
        internal static string ReputationStars(int reputation)
        {
            int filled=Mathf.Clamp(Mathf.RoundToInt(reputation/20f),0,5);
            return new string('★',filled)+new string('☆',5-filled);
        }
        void Start(){if(!player) player=FindFirstObjectByType<BoxInput>();}
        public void HideForPlacement()=>Close();
        void OnDisable()=>Close();
        void Close()
        {
            if(!shown) return;
            shown=false; if(staff){staff.CancelDismissal();staff.CloseProfile();} if(layout) layout.Cancel();
            if(!player || (counter && counter.day && counter.day.Phase==DayPhase.Report)) return;
            player.blocked=false;player.atCounter=false;player.skipClickFrame=Time.frameCount;
            Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        }
        void Update()
        {
            if(LegacyTabletDisabled)
            {
                if(shown) Close();
                return;
            }
            if(!counter || !player || !counter.day || !Prices) return;
            if(counter.day.Phase==DayPhase.Report || counter.day.Phase==DayPhase.Closing){Close();return;}
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;

            if(shown && tab==2 && k!=null && k.rKey.wasPressedThisFrame) layout.RotatePreview();
            if(shown && k!=null && k.escapeKey.wasPressedThisFrame){Back();return;}
            if(k==null || !k.tabKey.wasPressedThisFrame) return;
#else
            if(shown && tab==2 && Input.GetKeyDown(KeyCode.R)) layout.RotatePreview();
            if(shown && Input.GetKeyDown(KeyCode.Escape)){Back();return;}
            if(!Input.GetKeyDown(KeyCode.Tab)) return;
#endif
            if(shown){Close();return;}
            // `atCounter` is also used as the shared input-lock flag while the
            // player is cooking or serving.  Treating that flag as a blanket
            // tablet lock made Tab silently do nothing in the normal shop
            // position, even though the authored Tablet prefab was present.
            // Only active modal gameplay owns the lock; an idle counter state
            // must still allow the tablet to open.
            if(player.CarryingMeal || counter.Serving || (kitchen && kitchen.Busy) ||
               (player.blocked && !player.atCounter) || counter.day.Phase==DayPhase.Closing) return;
            Prices.Discover(counter.shelfRoot);
            ids.Clear();ids.AddRange(Prices.Ids);ids.Sort(System.StringComparer.Ordinal);
            index=Mathf.Clamp(index,0,Mathf.Max(0,ids.Count-1));
            Open(modern?Home:0);
            shown=true;player.blocked=true;player.atCounter=true;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        readonly string[] pages={"Prices","Supply","Furniture","Expansion","Staff"};
        void LegacyUI(BoxBarUI ui)
        {
            ui.Panel("Tablet",shown);
            if(!shown) return;
            if(ui.Button("Close",T("Tablet.Close"))){Close();return;}
            int chosen=ui.Tabs("Tab",tab,tabs);
            if(chosen!=tab){staff.CancelDismissal();layout.Cancel();tab=chosen;}
            for(int i=0;i<pages.Length;i++) ui.Panel(pages[i],tab==i);
            if(tab==0) DrawPrices(ui);
            if(tab==1) counter.GetComponent<SupplyPhone>().DrawTab(ui);
            if(tab==2) layout.DrawFurniture(ui);
            if(tab==3) layout.DrawExpansion(ui);
            if(tab==4) staff.DrawTab(ui);
        }
        const int Home=5, Recipes=6, Sales=7, Stock=8, Mail=9, Cart=10;
        static string[] Titles()=>new[]{T("Pad.Title.Prices"),T("Pad.Title.Market"),T("Pad.Title.Market"),T("Pad.Title.Expansion"),T("Pad.Title.Staff"),T("Pad.Title.Home"),T("Pad.Title.Recipes"),T("Pad.Title.Sales"),T("Pad.Title.Stock"),T("Pad.Title.Mail"),T("Pad.Title.Cart")};
        // The main-authored Home uses Tab0/1/3/4 for the four management cards
        // (Prices, Market, Expansion, Staff). Keep these authored text keys instead
        // of creating replacement Pad* buttons at runtime.
        static readonly string[] appKeys={"Tab1","PadRecipes","Tab0","Tab4","Tab3","PadSales","PadStock","PadMail"};
        static readonly int[] appTargets={1,Recipes,0,4,3,Sales,Stock,Mail};
        static readonly string[] padPages={"Prices","Supply","Furniture","Expansion","Staff","PadHome","PadRecipePage","PadSalesPage","PadStockPage","PadMailPage","PadCartPage"};
        SupplyPhone phone;
        StoreKitchen kitchen=>counter.kitchen;
        int shopTab=1, dish, material, fixture, quantity=1, cartPage;
        bool cakes;
        string feedback="";
        readonly List<OrderLine> lines=new();
        sealed class OrderLine
        {
            public Oisiku.RiceIngredientTable.Row raw;
            public int type,count;
            public string Name(ShopLayout layout)=>raw!=null ? raw.Name : layout.FurnitureName(type);
            public long Total(ShopLayout layout)=>(long)count*(raw!=null?IngredientContainer.Price(raw):layout.Cost(type));
        }

        void Open(int page)
        {
            staff.CancelDismissal();
            staff.CloseProfile();
            layout.Cancel();
            feedback="";
            tab=page;
            if(tab==1 || tab==2) shopTab=tab;
            if(tab==Recipes && kitchen)
                for(int i=0;i<kitchen.MenuCount;i++) if(kitchen.RecipeAt(i)==kitchen.Current) dish=i;
        }
        void Back()
        {
            if(tab==4 && staff.CloseProfile()) return;
            if(tab==Home || !modern) Close();
            else Open(tab==Cart?shopTab:Home);
        }
        bool modern=true;
        internal void RefreshUI(BoxBarUI ui)
        {
            // PadHome만 있다고 modern으로 판정하면, 구형 Tablet.prefab이
            // 로드된 씬에서도 존재하지 않는 Mat* 위젯을 계속 조회한다.
            // 실제 modern 상점 화면의 첫 authored 위젯까지 존재할 때만
            // modern 경로를 사용하고, 아니면 프리팹에 있는 legacy 화면을 사용한다.
            modern=ui.HasPanel("PadHome") && ui.HasPanel("MatRaw");
            ui.Panel("Tablet",shown);
            if(!shown) return;
            ui.BringPanelToFront("Tablet");
            ui.SetGameplayHudVisible(false);
            if(!modern){LegacyUI(ui);return;}
            if(!phone) phone=counter.GetComponent<SupplyPhone>();
            if(ui.Button("Close",T("Tablet.Close"))){Close();return;}
            if(tab!=Home && ui.Button("Tab2",tab==Cart?T("Tablet.BackShop"):T("Tablet.BackHome"))) Open(tab==Cart?shopTab:Home);
            var day=counter.day;
            ui.Label("PadStatus",Titles()[tab]);
            ui.Label("PadBalance",$"{day.Day}일차    {day.Clock}     ·     {day.Balance:N0}원");
            for(int i=0;i<padPages.Length;i++) ui.Panel(padPages[i],tab==i);
            switch(tab)
            {
                case Home:
                    ui.Label("PadGreeting",T("Pad.Greeting"));
                    ui.Label("PadSummary",$"{day.Status}     ·     평판 {day.Reputation:N0} {ReputationStars(day.Reputation)}     ·     직원 {staff.Count}명");
                    int alerts=phone.Queued+layout.DeliveryCount+staff.messes.Count+(staff.Troublemaker?1:0);
                    ui.Label("PadBadge",alerts==0?"":alerts.ToString());
                    for(int i=0;i<appKeys.Length;i++)
                        if(ui.AuthoredButton(appKeys[i])){Open(appTargets[i]);break;}
                    break;
                case 0: DrawPrices(ui); break;
                case 1: case 2: DrawShop(ui); break;
                case 3: ui.Label("PadLevel",string.Format(T("Pad.ShopScale"),layout.Level+1)); layout.DrawExpansion(ui); break;
                case 4: staff.DrawTab(ui); break;
                case Recipes: DrawRecipes(ui); break;
                case Sales: DrawSales(ui); break;
                case Stock: DrawStock(ui); break;
                case Mail: DrawMail(ui); break;
                case Cart: DrawCart(ui); break;
            }
        }

        void DrawShop(BoxBarUI ui)
        {
            bool raw=tab==1;
            string key=raw?"Mat":"Fur";
            if(ui.Button(key+"Raw",raw?T("Shop.Mat.Selected"):T("Shop.Mat.Unselected")) && !raw){Open(1);return;}
            if(ui.Button(key+"Fixtures",raw?T("Shop.Fur.Unselected"):T("Shop.Fur.Selected")) && raw){Open(2);return;}
            int units=0;
            foreach(var item in lines) units+=item.count;
            if(ui.Button(key+"Cart",string.Format(T("Shop.CartButton"),units))){Open(Cart);return;}
            if(raw && !kitchen){phone.DrawTab(ui);return;}
            var selected=new OrderLine();
            string info,block="";
            if(raw)
            {
                var rows=kitchen.Ingredients;
                if(rows==null || rows.Length==0){ui.Label("Kit",T("Shop.NoIngredients"));return;}
                material=Mathf.Clamp(material,0,rows.Length-1);
                int page=material/12;
                if(rows.Length>12 && ui.Button("Order",T("Shop.NextPage")))
                {
                    page=(page+1)%((rows.Length+11)/12);
                    material=page*12;
                }
                ui.Label("Kit",string.Format(T("Shop.IngredientSummary"),rows.Length,IngredientContainer.Capacity));
                for(int i=0;i<12 && page*12+i<rows.Length;i++)
                {
                    int idx=page*12+i;
                    var row=rows[idx];
                    if(ui.Button("Ingredient"+i,$"{row.Name}\n{IngredientContainer.Price(row):N0}원")){material=idx;feedback="";}
                }
                for(int i=0;i<12;i++) ui.Panel("MatMark"+i,i==material%12);
                var r=selected.raw=rows[material];
                ui.TabletArt("MatPreview","MatIcon"+material%12);
                info=string.Format(T("Shop.MatInfo"),IngredientContainer.Temperature(IngredientContainer.Needs(r)),r.PackGrams,IngredientContainer.Capacity,kitchen.Pantry.GetGrams(r.ID));
                ui.Label("Pending",phone.PendingText);
                ui.Label("Note",feedback.Length>0?feedback:phone.DeliveryNote);
                ui.Label("Purchases",string.Format(T("Shop.PurchaseNote"),counter.day.Purchases));
            }
            else
            {
                var catalog=FurnitureTable.Data.Rows;
                for(int i=0;i<layout.CatalogCount;i++)
                {
                    var row=catalog[i];
                    ui.Label("Name"+i,row.Name);
                    ui.FurnitureArt("FurIcon"+i,row.Icon);
                    if(ui.Button("Buy"+i,counter.Reputation<row.RequiredReputation ? string.Format(T("Shop.ReputationRequired"),row.RequiredReputation) : $"{row.Price:N0}원")){fixture=row.ID;feedback="";}
                }
                for(int i=0;i<layout.CatalogCount;i++) ui.Panel("FurMark"+i,i==fixture);
                selected.type=fixture;
                ui.FurnitureArt("FurPreview",catalog[fixture].Icon);
                block=layout.PurchaseBlock(fixture);
                info=catalog[fixture].Description+"\n"+block;
                ui.Label("Delivery",string.Format(T("Shop.FurnitureSummary"),layout.CatalogCount));
                ui.Label("Shipment",layout.DeliveryInfo+"\n"+feedback);
            }
            if(ui.Button(raw?"Minus":"FurMinus","−")) quantity=Mathf.Max(1,quantity-1);
            if(ui.Button(raw?"Plus":"FurPlus","+")) quantity=Mathf.Min(10,quantity+1);
            selected.count=quantity;
            ui.Label(raw?"Count":"FurCount",quantity+(raw?T("Unit.Box"):T("Unit.Piece")));
            ui.Label(key+"Product",selected.Name(layout));
            ui.Label(key+"Info",info);
            if(block.Length>0) return;
            if(ui.Button(key+"Add",$"담기    {selected.Total(layout):N0}원"))
            {
                var current=lines.Find(x=>x.raw==selected.raw && x.type==selected.type);
                if(current!=null && current.count+quantity>10){feedback=T("Shop.MaxPerItem");return;}
                if(current==null) lines.Add(selected); else current.count+=quantity;
                feedback=string.Format(T("Shop.AddedFeedback"),selected.Name(layout),quantity);
            }
            if(ui.Button(key+"Now",T("Shop.BuyNow"))) Checkout(new List<OrderLine>{selected});
        }

        bool Checkout(List<OrderLine> order)
        {
            long materialCost=0,fixtureCost=0;
            foreach(var line in order)
            {
                if(line.raw!=null) materialCost+=line.Total(layout);
                else
                {
                    string error=layout.PurchaseBlock(line.type);
                    if(error.Length>0){feedback=error;return false;}
                    fixtureCost+=line.Total(layout);
                }
            }
            if(!counter.day.PayCart(materialCost,fixtureCost))
            {feedback=T("Shop.CheckBalance");return false;}
            foreach(var line in order)
                if(line.raw!=null) phone.QueuePaid(line.raw,line.count);
                else layout.QueuePaid(line.type,line.count);
            feedback=string.Format(T("Shop.OrderComplete"),materialCost+fixtureCost);
            return true;
        }

        void DrawCart(BoxBarUI ui)
        {
            if(ui.Button("CartBack",T("Cart.ContinueShopping"))){Back();return;}
            int pagesCount=Mathf.Max(1,(lines.Count+4)/5);
            if(cartPage>0 && ui.Button("CartPrev",T("Common.Prev"))) cartPage--;
            if(cartPage+1<pagesCount && ui.Button("CartNext",T("Common.Next"))) cartPage++;
            cartPage=Mathf.Min(cartPage,pagesCount-1);
            ui.Label("CartPage",string.Format(T("Cart.PageIndicator"),cartPage+1,pagesCount));
            ui.Label("CartTitle",lines.Count==0?T("Cart.Empty"):string.Format(T("Cart.Summary"),lines.Count));
            for(int i=0;i<5;i++)
            {
                int idx=cartPage*5+i;
                ui.Panel("LinePanel"+i,idx<lines.Count);
                if(idx>=lines.Count) continue;
                var line=lines[idx];
                if(ui.Button("Less"+i,"−")) line.count--;
                if(ui.Button("More"+i,"+")) line.count=Mathf.Min(10,line.count+1);
                if(line.count==0){lines.RemoveAt(idx);feedback="";return;}
                ui.Label("LineName"+i,line.Name(layout));
                ui.Label("LineQty"+i,line.count.ToString());
                ui.Label("LinePrice"+i,$"{line.Total(layout):N0}원");
            }
            long raw=0,furniture=0;
            foreach(var line in lines)
                if(line.raw!=null) raw+=line.Total(layout); else furniture+=line.Total(layout);
            long after=counter.Balance-raw-furniture;
            ui.Label("ReceiptTitle",T("Cart.ReceiptTitle"));
            ui.Label("ReceiptText",string.Format(T("Cart.ReceiptText"),counter.Balance,raw,furniture,after));
            ui.Label("CartNote",after<0?T("Cart.InsufficientBalance"):feedback);
            if(lines.Count!=0 && after>=0 && ui.Button("CartPay",string.Format(T("Cart.PayButton"),raw+furniture)) && Checkout(lines))
            {lines.Clear();cartPage=0;quantity=1;}
        }

        void DrawRecipes(BoxBarUI ui)
        {
            if(!kitchen){ui.Label("DishName",T("Common.NeedKitchen"));return;}
            for(int i=0;i<Mathf.Min(7,kitchen.MenuCount);i++)
                if(ui.Button("DishPick"+i,(dish==i?"• ":"")+kitchen.RecipeAt(i).Name)){dish=i;feedback="";}
            var recipe=kitchen.RecipeAt(dish);
            ui.TabletArt("DishCover","DishThumb"+dish);
            ui.Label("DishName",recipe.Name);
            ui.Label("DishCost",string.Format(T("Recipes.DishCost"),recipe.ProductionCount,recipe.TrayCost,recipe.BasePrice));
            var formula=new System.Text.StringBuilder(T("Recipes.FormulaHeader"));
            int index=0;
            foreach(var r in kitchen.Ingredients)
            {
                if(!recipe.GramsPerTray.TryGetValue(r.ID,out var grams)) continue;
                if(index++>0) formula.Append(index%3==1?"\n":"     ");
                bool shortfall=kitchen.Pantry.GetGrams(r.ID)<grams;
                if(shortfall) formula.Append("<color=#B34A34>");
                formula.Append($"{r.Name} {grams:N0}g");
                if(shortfall) formula.Append("</color>");
            }
            ui.Label("DishFormula",formula.ToString());
            ui.Label("DishSteps",string.Join(" → ",System.Array.ConvertAll(recipe.Steps,BoxBarUI.StepName))+T("Recipes.ShortfallNote"));
            if(ui.Button("DishSelect",kitchen.Current==recipe?T("Recipes.CurrentMenu"):kitchen.Started?T("Recipes.ChangeAfterCooking"):T("Recipes.SelectMenu")))
                kitchen.SelectRecipe(dish);
        }
        void DrawStock(BoxBarUI ui)
        {
            if(ui.Button("StockRaw",cakes?T("Shop.Mat.Unselected"):T("Shop.Mat.Selected"))) cakes=false;
            if(ui.Button("StockCake",cakes?T("Stock.Cake.Selected"):T("Stock.Cake.Unselected"))) cakes=true;
            if(!kitchen){ui.Label("StockHead",T("Common.NeedKitchen"));return;}
            ui.Label("StockHead",cakes?T("Stock.HeadCake"):T("Stock.HeadRaw"));
            var slots=cakes?counter.shelfRoot.GetComponentsInChildren<DisplaySlot>():null;
            for(int i=0;i<12;i++)
            {
                bool used=i<(cakes?kitchen.MenuCount:kitchen.Ingredients.Length);
                ui.Panel("StockCard"+i,used);
                if(!used) continue;
                ui.TabletArt("StockIcon"+i,(cakes?"DishThumb":"MatIcon")+i);
                if(cakes)
                {
                    var recipe=kitchen.RecipeAt(i);
                    int total=0;
                    foreach(var slot in slots) if(slot.ItemId==StoreKitchen.Product(recipe)) total+=slot.Available;
                    ui.Label("StockRow"+i,$"{recipe.Name}      {total:N0}조각");
                }
                else
                {
                    var r=kitchen.Ingredients[i];
                    int boxed=0;
                    foreach(var bin in kitchen.Containers) if(bin && bin.Crate && bin.Item==r) boxed+=bin.Grams;
                    ui.Label("StockRow"+i,$"{r.Name}   {IngredientContainer.Temperature(IngredientContainer.Needs(r))}     {kitchen.Pantry.GetGrams(r.ID):N0}g / {boxed:N0}g");
                }
            }
        }
        void DrawSales(BoxBarUI ui)
        {
            var d=counter.day;
            long wages=(long)d.dailyWages+d.StaffWages;
            ui.Label("MetricName0",T("Sales.Revenue"));
            ui.Label("MetricName1",T("Sales.Profit"));
            ui.Label("MetricName2",T("Sales.Balance"));
            ui.Label("MetricAmount0",$"{d.Revenue:N0}원");
            ui.Label("MetricAmount1",$"{d.Profit-wages:N0}원");
            ui.Label("MetricAmount2",$"{d.Balance:N0}원");
            ui.Label("DailyInfo0",string.Format(T("Sales.DailyInfo0"),d.Day,d.Visits,d.Sales,d.Pieces,d.Discarded,d.PriceExits,d.TodayPoints.ToString("+0;-0;0")));
            ui.Label("DailyInfo1",string.Format(T("Sales.DailyInfo1"),d.SoldCost,d.WasteCost,wages,d.Hiring,d.Purchases,d.Investment));
        }
        void DrawMail(BoxBarUI ui)
        {
            ui.Label("AlertText0",T("Mail.SupplyHeader")+phone.PendingText+"   "+phone.DeliveryNote);
            ui.Label("AlertText1",T("Mail.FurnitureHeader")+layout.DeliveryInfo);
            ui.Label("AlertText2",string.Format(T("Mail.StaffHeader"),staff.Count,staff.messes.Count)+(staff.Troublemaker?T("Mail.TroublemakerActive"):T("Mail.NoTroublemaker")));
            ui.Label("AlertText3",string.Format(T("Mail.ExpansionInfo"),layout.Level+1,counter.Reputation));
            if(ui.Button("OpenAlert0",T("Tablet.Tab.Supply"))) Open(1);
            if(ui.Button("OpenAlert1",T("Tablet.Tab.Furniture"))) Open(2);
            if(ui.Button("OpenAlert2",T("Tablet.Tab.Staff"))) Open(4);
            if(ui.Button("OpenAlert3",T("Mail.OpenExpansionCondition"))) Open(3);
        }

        void DrawPrices(BoxBarUI ui)
        {
            ui.Label("PriceTitle",T("Prices.Title"));
            if(ids.Count==0) ui.Label("Empty",T("Prices.Empty"));
            else
            {
                if(ui.Button("Prev",T("Common.Prev"))) index=(index+ids.Count-1)%ids.Count;
                if(ui.Button("Next",T("Common.Next"))) index=(index+1)%ids.Count;
                string id=ids[index];
                ui.Label("Product",$"{index+1}/{ids.Count}     {Prices.Title(id)}    ({id})");
                string[] names={T("Prices.Col.Grade"),T("Prices.Col.Standard"),T("Prices.Col.Adjust"),T("Prices.Col.Margin"),T("Prices.Col.Chance"),T("Prices.Col.Restore")};

                for(int i=0;i<6;i++) ui.Label("Column"+i,names[i]);
                for(int i=0;i<4;i++)
                {
                    var g=grades[i];
                    int price=Prices.GetPrice(id,g), standard=Prices.Standard(id,g);

                    ui.Label("Grade"+i,g+T("Unit.Grade"));
                    ui.Label("Standard"+i,standard+T("Unit.Won"));
                    if(ui.Button("Down"+i,"-5")) Prices.SetPrice(id,g,price-5);
                    ui.Label("Price"+i,price+T("Unit.Won"));
                    if(ui.Button("Up"+i,"+5")) Prices.SetPrice(id,g,price+5);
                    int margin=price-Prices.UnitCost(id,counter.day.pieceCost);


                    ui.Label("Margin"+i,margin+T("Unit.Won"));

                    ui.Label("Chance"+i,Mathf.RoundToInt(Prices.Chance(price,g,1,id)*100)+"%");
                    if(ui.Button("Restore"+i,T("Prices.Col.Restore"))) Prices.SetPrice(id,g,standard);
                }
                ui.Label("Estimate",T("Prices.EstimateNote"));
                ui.Label("Limits",counter.kitchen?T("Prices.Limits.Kitchen"):T("Prices.Limits.NoKitchen"));
            }
        }
    }
}
