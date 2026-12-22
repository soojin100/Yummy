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
        void OnGUI()
        {
            if(!shown || !counter || counter.day.Phase==DayPhase.Report) return;
            var old=GUI.matrix;
            var font=GUI.skin.font;
            if(counter.font) GUI.skin.font=counter.font;
            float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/860f,Screen.height/650f));
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float x=Screen.width/scale/2-385,y=Screen.height/scale/2-230;
            GUI.color=new Color(.08f,.13f,.16f,.99f);
            GUI.DrawTexture(new Rect(x-12,y-72,794,606),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.Label(new Rect(x+10,y-61,620,30),$"Day {counter.day.Day}   {counter.day.Clock}   {counter.day.Status}       잔액 {counter.Balance:N0}원       평판 {counter.Reputation}");
            if(GUI.Button(new Rect(x+670,y-64,95,29),"닫기  T")) Close();
            int chosen=GUI.Toolbar(new Rect(x,y-25,770,40),tab,tabs);
            if(chosen!=tab){layout.Cancel();tab=chosen;}
            GUI.BeginGroup(new Rect(x,y+24,770,500),GUI.skin.box);
            if(tab==0) DrawPrices();
            if(tab==1) counter.GetComponent<SupplyPhone>().DrawTab();
            if(tab==2) layout.DrawFurniture(player);
            if(tab==3) layout.DrawExpansion();
            if(tab==4) staff.DrawTab();
            GUI.EndGroup();GUI.skin.font=font;GUI.matrix=old;
        }
        void DrawPrices()
        {
            GUI.Label(new Rect(24,16,430,28),"판매 가격 관리     /     변경 즉시 적용");
            if(ids.Count==0) GUI.Label(new Rect(25,75,680,40),"등록된 떡이 없습니다. 상품 상자를 준비하세요.");
            else
            {
                if(GUI.Button(new Rect(20,54,70,32),"이전")) index=(index+ids.Count-1)%ids.Count;
                if(GUI.Button(new Rect(678,54,70,32),"다음")) index=(index+1)%ids.Count;
                string id=ids[index];
                GUI.Label(new Rect(125,59,530,30),$"{index+1}/{ids.Count}     {Prices.Title(id)}    ({id})");
                string[] names={"등급","권장가","판매가 조정","조각 이익","예상 구매율","복원"};
                int[] cols={24,94,245,435,540,675};
                for(int i=0;i<6;i++) GUI.Label(new Rect(cols[i],103,115,26),names[i]);
                for(int i=0;i<4;i++)
                {
                    var g=grades[i];
                    int price=Prices.GetPrice(id,g), standard=StorePricing.Recommended(g);
                    float top=132+i*44;
                    GUI.Label(new Rect(28,top+5,50,30),g+"급");
                    GUI.Label(new Rect(93,top+5,75,30),standard+"원");
                    if(GUI.Button(new Rect(188,top,54,32),"-5")) Prices.SetPrice(id,g,price-5);
                    GUI.Label(new Rect(263,top+5,80,30),price+"원");
                    if(GUI.Button(new Rect(331,top,54,32),"+5")) Prices.SetPrice(id,g,price+5);
                    int margin=price-counter.day.pieceCost;
                    var c=GUI.color;
                    if(margin<0) GUI.color=new Color(1,.44f,.4f);
                    GUI.Label(new Rect(435,top+5,100,30),margin+"원");
                    GUI.color=c;
                    GUI.Label(new Rect(553,top+5,75,30),Mathf.RoundToInt(Prices.Chance(price,g)*100)+"%");
                    if(GUI.Button(new Rect(652,top,95,32),"권장가")) Prices.SetPrice(id,g,standard);
                }
                GUI.Label(new Rect(24,321,730,24),"예상 구매율은 보통 민감도 기준입니다. 이미 집은 떡은 기존 가격으로 계산합니다.");
                GUI.Label(new Rect(24,348,730,24),"조각당 30~450원     /     F급 판매 불가     /     영업 시간은 계속 흐릅니다.");
            }
        }
    }
}
