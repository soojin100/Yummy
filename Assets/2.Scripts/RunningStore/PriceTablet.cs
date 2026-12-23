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
        void Start(){if(!player) player=FindObjectOfType<BoxInput>();}
        public void HideForPlacement()=>Close();
        void OnDisable()=>Close();
        void Close()
        {
            if(!shown) return;
            shown=false; if(layout) layout.Cancel();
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
            if(shown && tab==1 && k!=null && k.qKey.wasPressedThisFrame && counter.kitchen) counter.kitchen.Cycle();
            if(shown && tab==2 && k!=null && k.rKey.wasPressedThisFrame) layout.RotatePreview();
            if(k==null || !(k.tKey.wasPressedThisFrame || (shown && k.escapeKey.wasPressedThisFrame))) return;
#else
            if(shown && tab==2 && Input.GetKeyDown(KeyCode.R)) layout.RotatePreview();
            if(!Input.GetKeyDown(KeyCode.T) && !(shown && Input.GetKeyDown(KeyCode.Escape))) return;
#endif
            if(shown){Close();return;}
            if(player.CarryingMeal || player.blocked || player.atCounter || counter.day.Phase==DayPhase.Closing) return;
            Prices.Discover(counter.shelfRoot);
            ids.Clear();ids.AddRange(Prices.Ids);ids.Sort(System.StringComparer.Ordinal);
            index=Mathf.Clamp(index,0,Mathf.Max(0,ids.Count-1));
            shown=true;player.blocked=true;player.atCounter=true;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        readonly string[] pages={"Prices","Supply","Furniture","Expansion","Staff"};
        internal void RefreshUI(BoxBarUI ui)
        {
            ui.Panel("Tablet",shown);
            if(!shown) return;
            if(ui.Button("Close","닫기  T")){Close();return;}
            int chosen=ui.Tabs("Tab",tab,tabs);
            if(chosen!=tab){layout.Cancel();tab=chosen;}
            for(int i=0;i<pages.Length;i++) ui.Panel(pages[i],tab==i);
            if(tab==0) DrawPrices(ui);
            if(tab==1) counter.GetComponent<SupplyPhone>().DrawTab(ui);
            if(tab==2) layout.DrawFurniture(ui);
            if(tab==3) layout.DrawExpansion(ui);
            if(tab==4) staff.DrawTab(ui);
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
