using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Oisiku.Boxes
{
    [DisallowMultipleComponent]
    public sealed class PriceTablet : MonoBehaviour
    {
        public TakeoutCounter counter;
        public BoxInput player;
        readonly List<string> ids=new List<string>();
        readonly BoxGrade[] grades={BoxGrade.S,BoxGrade.A,BoxGrade.B,BoxGrade.C};
        public ShopLayout layout;
        public ShopStaff staff;
        readonly string[] tabs={"가격 설정","재료 발주","가구 구매","매장 확장","직원 관리"};
        int tab;
        int index;
        bool shown;
        StorePricing Prices=>counter.pricing;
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
            if(!counter || !player || !counter.day || !Prices) return;
            if(counter.day.Phase==DayPhase.Report || counter.day.Phase==DayPhase.Closing){Close();return;}
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;

            if(shown && tab==2 && k!=null && k.rKey.wasPressedThisFrame) layout.RotatePreview();
            if(shown && k!=null && k.escapeKey.wasPressedThisFrame){Back();return;}
            if(k==null || !k.tKey.wasPressedThisFrame) return;
#else
            if(shown && tab==2 && Input.GetKeyDown(KeyCode.R)) layout.RotatePreview();
            if(shown && Input.GetKeyDown(KeyCode.Escape)){Back();return;}
            if(!Input.GetKeyDown(KeyCode.T)) return;
#endif
            if(shown){Close();return;}
            if(player.CarryingMeal || player.blocked || player.atCounter || counter.day.Phase==DayPhase.Closing) return;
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
            if(ui.Button("Close","닫기  T")){Close();return;}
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
        static readonly string[] titles={"가격 관리","떡집 마켓","떡집 마켓","매장 확장","직원 관리","Yummy Pad","레시피북","매출 관리","재고 관리","알림","장바구니"};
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
            public RainbowBridge.RiceIngredientTable.Row raw;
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
            modern=ui.HasPanel("PadHome");
            ui.Panel("Tablet",shown);
            if(!shown) return;
            if(!modern){LegacyUI(ui);return;}
            if(!phone) phone=counter.GetComponent<SupplyPhone>();
            if(ui.Button("Close","닫기  T")){Close();return;}
            if(tab!=Home && ui.Button("Tab2",tab==Cart?"〈 상점":"〈 홈")) Open(tab==Cart?shopTab:Home);
            var day=counter.day;
            ui.Label("PadStatus",titles[tab]);
            ui.Label("PadBalance",$"{day.Day}일차    {day.Clock}     ·     {day.Balance:N0}원");
            for(int i=0;i<padPages.Length;i++) ui.Panel(padPages[i],tab==i);
            switch(tab)
            {
                case Home:
                    ui.Label("PadGreeting","오늘의 떡집");
                    ui.Label("PadSummary",$"{day.Status}     ·     평판 {day.Reputation:N0}     ·     직원 {staff.Count}명");
                    int alerts=phone.Queued+layout.DeliveryCount+staff.messes.Count+(staff.Troublemaker?1:0);
                    ui.Label("PadBadge",alerts==0?"":alerts.ToString());
                    for(int i=0;i<appKeys.Length;i++)
                        if(ui.AuthoredButton(appKeys[i])){Open(appTargets[i]);break;}
                    break;
                case 0: DrawPrices(ui); break;
                case 1: case 2: DrawShop(ui); break;
                case 3: ui.Label("PadLevel",$"매장 규모    {layout.Level+1} / 3"); layout.DrawExpansion(ui); break;
                case 4: staff.DrawTab(ui); break;
                case Recipes: DrawRecipes(ui); break;
                case Sales: DrawSales(ui); break;
                case Stock: DrawStock(ui); break;
                case Mail: DrawMail(ui); break;
                case Cart: DrawCart(ui); break;
            }
        }

        static readonly string[] uses={
            "완성한 떡을 상온에 진열합니다.","냉장 떡을 보관하고 판매합니다.","냉동 떡을 보관하고 판매합니다.",
            "상품 상자를 올려놓습니다.","식사 손님에게 좌석을 제공합니다.","빈 쟁반과 완성된 떡을 보관합니다.",
            "여러 쟁반을 실어 밀고 이동합니다.","한 판 분량의 떡을 담습니다."
        };
        void DrawShop(BoxBarUI ui)
        {
            bool raw=tab==1;
            string key=raw?"Mat":"Fur";
            if(ui.Button(key+"Raw",raw?"• 재료":"재료") && !raw){Open(1);return;}
            if(ui.Button(key+"Fixtures",raw?"가구 · 설비":"• 가구 · 설비") && raw){Open(2);return;}
            int units=0;
            foreach(var item in lines) units+=item.count;
            if(ui.Button(key+"Cart",$"장바구니    {units}")){Open(Cart);return;}
            if(raw && !kitchen){phone.DrawTab(ui);return;}
            var selected=new OrderLine();
            string info,block="";
            if(raw)
            {
                var rows=kitchen.Ingredients;
                if(rows==null || rows.Length==0){ui.Label("Kit","등록된 재료 없음");return;}
                material=Mathf.Clamp(material,0,rows.Length-1);
                int page=material/12;
                if(rows.Length>12 && ui.Button("Order","다음 목록"))
                {
                    page=(page+1)%((rows.Length+11)/12);
                    material=page*12;
                }
                ui.Label("Kit",$"전체 {rows.Length}종  ·  한 상자 {IngredientContainer.Capacity}팩");
                for(int i=0;i<12 && page*12+i<rows.Length;i++)
                {
                    int idx=page*12+i;
                    var row=rows[idx];
                    if(ui.Button("Ingredient"+i,$"{row.Name}\n{IngredientContainer.Price(row):N0}원")){material=idx;feedback="";}
                }
                for(int i=0;i<12;i++) ui.Panel("MatMark"+i,i==material%12);
                var r=selected.raw=rows[material];
                ui.TabletArt("MatPreview","MatIcon"+material%12);
                info=$"{IngredientContainer.Temperature(IngredientContainer.Needs(r))} 보관   ·   {r.PackGrams:N0}g × {IngredientContainer.Capacity}팩\n조리 가능 재고  {kitchen.Pantry.GetGrams(r.ID):N0}g";
                ui.Label("Pending",phone.PendingText);
                ui.Label("Note",feedback.Length>0?feedback:phone.DeliveryNote);
                ui.Label("Purchases",$"오늘 발주 {counter.day.Purchases:N0}원    ·    배송 상자는 입고 구역에서 수령하세요.");
            }
            else
            {
                for(int i=0;i<(kitchen?8:5);i++)
                {
                    int type=layout.CatalogType(i);
                    ui.Label("Name"+i,layout.FurnitureName(type));
                    string reason=layout.PurchaseBlock(type);
                    if(ui.Button("Buy"+i,reason.Length>0?reason:$"{layout.Cost(type):N0}원")){fixture=i;feedback="";}
                }
                for(int i=0;i<8;i++) ui.Panel("FurMark"+i,i==fixture);
                selected.type=layout.CatalogType(fixture);
                ui.TabletArt("FurPreview","FurIcon"+fixture);
                block=layout.PurchaseBlock(selected.type);
                info=uses[fixture]+"\n"+(block.Length>0?block:layout.NextTier(selected.type));
                ui.Label("Delivery","입고 구역에서 좌클릭으로 개봉하고 꺼내세요.");
                ui.Label("Shipment",layout.DeliveryInfo+"\n"+feedback);
            }
            if(ui.Button(raw?"Minus":"FurMinus","−")) quantity=Mathf.Max(1,quantity-1);
            if(ui.Button(raw?"Plus":"FurPlus","+")) quantity=Mathf.Min(10,quantity+1);
            selected.count=quantity;
            ui.Label(raw?"Count":"FurCount",quantity+(raw?"상자":"개"));
            ui.Label(key+"Product",selected.Name(layout));
            ui.Label(key+"Info",info);
            if(block.Length>0) return;
            if(ui.Button(key+"Add",$"담기    {selected.Total(layout):N0}원"))
            {
                var current=lines.Find(x=>x.raw==selected.raw && x.type==selected.type);
                if(current!=null && current.count+quantity>10){feedback="한 상품은 최대 10개까지 담을 수 있습니다.";return;}
                if(current==null) lines.Add(selected); else current.count+=quantity;
                feedback=selected.Name(layout)+"  "+quantity+"개 담았습니다.";
            }
            if(ui.Button(key+"Now","바로 주문")) Checkout(new List<OrderLine>{selected});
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
            {feedback="잔액과 영업 상태를 확인하세요.";return false;}
            foreach(var line in order)
                if(line.raw!=null) phone.QueuePaid(line.raw,line.count);
                else layout.QueuePaid(line.type,line.count);
            feedback=$"주문 완료  ·  {materialCost+fixtureCost:N0}원";
            return true;
        }

        void DrawCart(BoxBarUI ui)
        {
            if(ui.Button("CartBack","계속 쇼핑")){Back();return;}
            int pagesCount=Mathf.Max(1,(lines.Count+4)/5);
            if(cartPage>0 && ui.Button("CartPrev","이전")) cartPage--;
            if(cartPage+1<pagesCount && ui.Button("CartNext","다음")) cartPage++;
            cartPage=Mathf.Min(cartPage,pagesCount-1);
            ui.Label("CartPage",$"{cartPage+1} / {pagesCount}");
            ui.Label("CartTitle",lines.Count==0?"장바구니가 비어 있습니다.":$"상품 {lines.Count}종   ·   수량을 0으로 낮추면 삭제됩니다.");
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
            ui.Label("ReceiptTitle","주문 내역");
            ui.Label("ReceiptText",$"보유금     {counter.Balance:N0}원\n재료        {raw:N0}원\n가구        {furniture:N0}원\n\n구매 후     {after:N0}원");
            ui.Label("CartNote",after<0?"잔액이 부족합니다.":feedback);
            if(lines.Count!=0 && after>=0 && ui.Button("CartPay",$"{raw+furniture:N0}원 주문하기") && Checkout(lines))
            {lines.Clear();cartPage=0;quantity=1;}
        }

        void DrawRecipes(BoxBarUI ui)
        {
            if(!kitchen){ui.Label("DishName","주방 연결 필요");return;}
            for(int i=0;i<Mathf.Min(7,kitchen.MenuCount);i++)
                if(ui.Button("DishPick"+i,(dish==i?"• ":"")+kitchen.RecipeAt(i).Name)){dish=i;feedback="";}
            var recipe=kitchen.RecipeAt(dish);
            ui.TabletArt("DishCover","DishThumb"+dish);
            ui.Label("DishName",recipe.Name);
            ui.Label("DishCost",$"한 판 {recipe.ProductionCount}조각   ·   원가 {recipe.TrayCost:N0}원\n조각 기준가 {recipe.BasePrice:N0}원");
            var formula=new System.Text.StringBuilder("한 판에 필요한 재료\n");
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
            ui.Label("DishSteps",string.Join(" → ",System.Array.ConvertAll(recipe.Steps,BoxBarUI.StepName))+"\n부족한 재료는 붉은색으로 표시됩니다.");
            if(ui.Button("DishSelect",kitchen.Current==recipe?"현재 조리 메뉴":kitchen.Started?"조리가 끝난 뒤 변경 가능":"조리 메뉴로 선택"))
                kitchen.SelectRecipe(dish);
        }
        void DrawStock(BoxBarUI ui)
        {
            if(ui.Button("StockRaw",cakes?"재료":"• 재료")) cakes=false;
            if(ui.Button("StockCake",cakes?"• 진열된 떡":"진열된 떡")) cakes=true;
            if(!kitchen){ui.Label("StockHead","주방 연결 필요");return;}
            ui.Label("StockHead",cakes?"판매대별 수량 합계  ·  예약분 제외":"조리 가능 재고  /  상자 속 재료");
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
            ui.Label("MetricName0","오늘 매출");
            ui.Label("MetricName1","예상 순이익");
            ui.Label("MetricName2","보유금");
            ui.Label("MetricAmount0",$"{d.Revenue:N0}원");
            ui.Label("MetricAmount1",$"{d.Profit-wages:N0}원");
            ui.Label("MetricAmount2",$"{d.Balance:N0}원");
            ui.Label("DailyInfo0",$"영업 현황     {d.Day}일차\n\n방문 {d.Visits}명   ·   결제 {d.Sales}건\n판매 {d.Pieces}조각   ·   폐기 {d.Discarded}조각\n가격으로 인한 구매 포기 {d.PriceExits}건\n오늘 평판 변화 {d.TodayPoints:+0;-0;0}");
            ui.Label("DailyInfo1",$"비용과 지출\n\n판매 원가 {d.SoldCost:N0}원   ·   폐기 {d.WasteCost:N0}원\n예정 급여 {wages:N0}원\n채용 및 퇴직금 {d.Hiring:N0}원\n재료 발주 {d.Purchases:N0}원   ·   투자 {d.Investment:N0}원");
        }
        void DrawMail(BoxBarUI ui)
        {
            ui.Label("AlertText0","재료 주문\n"+phone.PendingText+"   "+phone.DeliveryNote);
            ui.Label("AlertText1","가구 배송\n"+layout.DeliveryInfo);
            ui.Label("AlertText2",$"직원 {staff.Count}명  ·  바닥 청소 {staff.messes.Count}곳\n"+(staff.Troublemaker?"진상 손님 대응 필요":"매장에 진상 손님이 없습니다."));
            ui.Label("AlertText3","매장 확장\n현재 "+(layout.Level+1)+"단계   ·   평판 "+counter.Reputation);
            if(ui.Button("OpenAlert0","재료 발주")) Open(1);
            if(ui.Button("OpenAlert1","가구 구매")) Open(2);
            if(ui.Button("OpenAlert2","직원 관리")) Open(4);
            if(ui.Button("OpenAlert3","확장 조건")) Open(3);
        }

        void DrawPrices(BoxBarUI ui)
        {
            ui.Label("PriceTitle","판매 가격 관리     /     변경 즉시 적용");
            if(ids.Count==0) ui.Label("Empty","등록된 떡이 없습니다. 상품 상자를 준비하세요.");
            else
            {
                if(ui.Button("Prev","이전")) index=(index+ids.Count-1)%ids.Count;
                if(ui.Button("Next","다음")) index=(index+1)%ids.Count;
                string id=ids[index];
                ui.Label("Product",$"{index+1}/{ids.Count}     {Prices.Title(id)}    ({id})");
                string[] names={"등급","권장가","판매가 조정","조각 이익","예상 구매율","복원"};

                for(int i=0;i<6;i++) ui.Label("Column"+i,names[i]);
                for(int i=0;i<4;i++)
                {
                    var g=grades[i];
                    int price=Prices.GetPrice(id,g), standard=Prices.Standard(id,g);

                    ui.Label("Grade"+i,g+"급");
                    ui.Label("Standard"+i,standard+"원");
                    if(ui.Button("Down"+i,"-5")) Prices.SetPrice(id,g,price-5);
                    ui.Label("Price"+i,price+"원");
                    if(ui.Button("Up"+i,"+5")) Prices.SetPrice(id,g,price+5);
                    int margin=price-Prices.UnitCost(id,counter.day.pieceCost);


                    ui.Label("Margin"+i,margin+"원");

                    ui.Label("Chance"+i,Mathf.RoundToInt(Prices.Chance(price,g,1,id)*100)+"%");
                    if(ui.Button("Restore"+i,"권장가")) Prices.SetPrice(id,g,standard);
                }
                ui.Label("Estimate","예상 구매율은 보통 민감도 기준입니다. 이미 집은 떡은 기존 가격으로 계산합니다.");
                ui.Label("Limits",counter.kitchen?"조각당 30~15,000원   /   F급 판매 불가   /   영업 시간은 계속 흐릅니다.":"조각당 30~450원     /     F급 판매 불가     /     영업 시간은 계속 흐릅니다.");
            }
        }
    }
}
