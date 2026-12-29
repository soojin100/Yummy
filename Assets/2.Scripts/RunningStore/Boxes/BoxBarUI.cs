using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Oisiku;

namespace Oisiku.Boxes
{
    [RequireComponent(typeof(FiveBoxInventory))]
    public sealed partial class BoxBarUI : MonoBehaviour
    {
        public Canvas canvas;
        public Font font;
        readonly Dictionary<string,GameObject> panels=new Dictionary<string,GameObject>();
        readonly Dictionary<string,Text> labels=new Dictionary<string,Text>();
        readonly Dictionary<string,GameObject> controls=new Dictionary<string,GameObject>();
        readonly HashSet<string> visible=new HashSet<string>();
        readonly HashSet<string> missing=new HashSet<string>();
        string clicked;
        Text currencyLabel;
        RectTransform currencyChip, coinRt;
        string lastCurrency="";
        float curPunch, coinPhase;
        RectTransform dishRow, dishContent;
        ScrollRect dishScroll;
        Image[] slotIcons;
        string dishSig="";
        float nextDish;
        int trackedId;                       // 추적 중인 요리(클릭) — 0이면 없음
        RectTransform stepStrip;             // 추적 요리의 조리 단계 띠
        GameObject tipGo; RectTransform tipRt; Text tip;  // 재료 이름 호버 툴팁
        GameObject keyHintGo; RectTransform keyHintRt; Image keyHintCap, keyHintMouse; Text keyHintLabel; // 상호작용 키 아이콘(대상 위치)
        Font hudFont;
        int stepsShown; float nextStep;      // 단계 순차 표시 상태
        RiceIngredientTable ingTable;
        RiceCakeTable riceTable;
        // DESIGN.md spacing/icon tokens; card height is two --space-16 units.
        const float CardH=224f, CardPad=12f, DishSize=64f, IngSize=24f, IngGap=4f, CardGap=12f;
        const float QuantityWidth=76f;
        RiceCakeTable.Row lastStepRecipe;
        FiveBoxInventory bag;
        BoxInput input;
        TakeoutCounter counter;
        PriceTablet tablet;
        ShopLayout layout;
        void Start()
        {
            bag=GetComponent<FiveBoxInventory>();
            input=GetComponent<BoxInput>();
            counter=FindFirstObjectByType<TakeoutCounter>();
            if(!canvas || !counter){enabled=false;return;}
            tablet=counter.GetComponent<PriceTablet>();
            layout=counter.GetComponent<ShopLayout>();
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
                panels[t.name]=t.gameObject;
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
            {
                if(IsUnderYummy(text.transform)) continue; // HUD 요소는 자동숨김/라벨 시스템에서 제외
                var key=text.name;
                if(!text.font || text.font.name=="LegacyRuntime" || text.font.name=="Arial")
                    text.font=font?font:counter.font;
                labels[key]=text;
                var button=text.transform.parent.GetComponent<Button>();
                controls[key]=button?button.gameObject:text.gameObject;
                if(button) button.onClick.AddListener(()=>clicked=key);
            }
            if(panels.TryGetValue("Yummy Grid Eye",out var eye))
                eye.GetComponent<Button>().onClick.AddListener(()=>layout.ToggleGrid(input));
            // 편집모드에서 미리 구워 둔 HUD가 있으면 그걸 bind, 없으면 런타임 생성(= 과거 동작).
            if(!BindSlotIcons()) BuildSlotIcons();
            if(panels.ContainsKey("Yummy Currency") && panels.ContainsKey("Yummy Dishes")) BindTopHud();
            else BuildTopHud();
        }

        // "Yummy …" 루트 아래 요소인지(편집모드에 authored된 HUD) — 자동숨김 대상에서 빼기 위함.
        static bool IsUnderYummy(Transform t)
        {
            for(var p=t; p!=null; p=p.parent)
                if(p.name.StartsWith("Yummy ")) return true;
            return false;
        }

        // 편집모드에 authored된 슬롯 아이콘(SlotIcon0..)이 있으면 그걸 집는다. 없으면 false → 런타임 생성.
        bool BindSlotIcons()
        {
            var arr = new Image[FiveBoxInventory.Capacity];
            bool any=false;
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
                if(panels.TryGetValue("SlotIcon"+i, out var g) && g){ arr[i]=g.GetComponent<Image>(); any = any || arr[i]; }
            if(!any) return false;
            slotIcons = arr;
            return true;
        }

        // 편집모드에 authored된 상단 HUD(칩·주문 컨테이너·단계·툴팁)를 참조로 집는다(런타임 생성과 동일 결과).
        void BindTopHud()
        {
            hudFont = font ? font : counter.font;
            if(labels.TryGetValue("Status", out var st) && st)
            {
                st.gameObject.SetActive(false);
                var pimg = st.transform.parent ? st.transform.parent.GetComponent<Image>() : null;
                if(pimg) pimg.enabled=false;
            }
            if(panels.TryGetValue("Yummy Currency", out var chip) && chip) currencyChip = chip.GetComponent<RectTransform>();
            if(panels.TryGetValue("Coin", out var coin) && coin) coinRt = coin.GetComponent<RectTransform>();
            if(panels.TryGetValue("Currency", out var cur) && cur) currencyLabel = cur.GetComponent<Text>();
            if(panels.TryGetValue("Yummy Dishes", out var dr) && dr) dishRow = dr.GetComponent<RectTransform>();
            if(panels.TryGetValue("Yummy Steps", out var ss) && ss){ stepStrip = ss.GetComponent<RectTransform>(); stepStrip.gameObject.SetActive(false); }
            if(panels.TryGetValue("Yummy Tip", out var tp) && tp)
            {
                tipGo = tp; tipRt = tp.GetComponent<RectTransform>();
                if(panels.TryGetValue("TipText", out var tt) && tt) tip = tt.GetComponent<Text>();
                tipGo.SetActive(false);
            }
            // authored HUD 텍스트는 Start 폰트보정에서 제외되므로 bind 시 런타임 폰트를 강제 지정(빈 폰트→안 보임 방지).
            if(currencyLabel){ if(!currencyLabel.font) currencyLabel.font = hudFont; currencyLabel.text = counter.Balance.ToString("N0")+"냥"; }
            if(tip) tip.font = hudFont;
            if(panels.TryGetValue("Yummy KeyHint", out var kh) && kh)
            {
                keyHintGo = kh; keyHintRt = kh.GetComponent<RectTransform>();
                if(panels.TryGetValue("KeyCap", out var cap) && cap) keyHintCap = cap.GetComponent<Image>();
                if(panels.TryGetValue("KeyCapText", out var ck) && ck){ keyHintLabel = ck.GetComponent<Text>(); if(keyHintLabel) keyHintLabel.font = hudFont; }
                if(panels.TryGetValue("KeyMouse", out var mo) && mo) keyHintMouse = mo.GetComponent<Image>();
                keyHintGo.SetActive(false);
            }
            dishSig = "\uFFFF"; // 강제 1회 재구성
            RefreshDishCards();
        }

        internal void Label(string key,string value)
        {
            if(key=="Status"){ if(currencyLabel){ if(value!=lastCurrency){ lastCurrency=value; curPunch=1f; } currencyLabel.text=value; } return; }
            if(!labels.TryGetValue(key,out var label) || !label)
            {
                if(missing.Add(key)) Debug.LogWarning($"Shop Canvas에서 {key} 텍스트 연결을 확인하세요.",canvas);
                return;
            }
            visible.Add(key);
            label.text=value;
        }
        internal bool Button(string key,string title)
        {
            Label(key,title);
            return clicked==key;
        }
        internal int Tabs(string prefix,int current,string[] names)
        {
            for(int i=0;i<names.Length;i++)
                if(Button(prefix+i,(i==current?"• ":"")+names[i])) current=i;
            return current;
        }
        internal bool AuthoredButton(string key)
        {
            visible.Add(key);
            return clicked==key;
        }
        internal bool HasPanel(string key)=>panels.ContainsKey(key);

        // Only bind existing scene Images. Keep the authored sprite as a fallback.
        readonly Dictionary<string,Sprite> originalArt=new();
        readonly Dictionary<string,Sprite> furnitureIcons=new();
        internal void FurnitureArt(string key,string path)
        {
            if(!panels.TryGetValue(key,out var target) || !target.TryGetComponent<Image>(out var image)) return;
            if(!furnitureIcons.TryGetValue(path,out var sprite)) furnitureIcons[path]=sprite=Resources.Load<Sprite>(path);
            if(sprite && image.sprite!=sprite) image.sprite=sprite;
        }
        internal void TabletArt(string key,string source)
        {
            if(!panels.TryGetValue(key,out var target) || !target || !target.TryGetComponent<Image>(out var img)) return;
            if(!originalArt.ContainsKey(key)) originalArt[key]=img.sprite;
            if(!originalArt.TryGetValue(source,out var sprite))
            {
                if(!panels.TryGetValue(source,out var from) || !from || !from.TryGetComponent<Image>(out var image)) return;
                originalArt[source]=sprite=image.sprite;
            }
            img.sprite=sprite;
        }
        internal void Panel(string key,bool show)
        {
            if(panels.TryGetValue(key, out var go) && go && go.activeSelf!=show) go.SetActive(show);
        }

        void LateUpdate()
        {
            if(Time.unscaledTime>=nextDish){ nextDish=Time.unscaledTime+0.4f; RefreshDishCards(); }
#if ENABLE_INPUT_SYSTEM
            bool gridKey=UnityEngine.InputSystem.Keyboard.current?.hKey.wasPressedThisFrame==true;
#else
            bool gridKey=Input.GetKeyDown(KeyCode.H);
#endif
            if(gridKey && !input.atCounter && Time.timeScale>0 && (!counter.kitchen || !counter.kitchen.Busy))
                layout.ToggleGrid(input);
            Panel("Grid Eye Open",layout.GridVisible);
            Panel("Grid Eye Closed",!layout.GridVisible);
            AnimateCurrency();
            UpdateKeyHint();
            if(stepStrip && stepStrip.gameObject.activeSelf && stepsShown<stepStrip.childCount && Time.unscaledTime>=nextStep)
            { stepStrip.GetChild(stepsShown).gameObject.SetActive(true); stepsShown++; nextStep=Time.unscaledTime+0.22f; }
            visible.Clear();
            Panel("Inventory",!input.blocked || layout.Carrying);
            Label("Aim","+");
            string action=input.Message.Length>0?input.Message:input.FocusAction;
            bool showFocus=!input.blocked && !layout.Carrying && (input.FocusName.Length>0 || action.Length>0);
            Panel("FocusBackdrop",showFocus);
            if(showFocus)
            {
                Label("FocusName",input.FocusName);
                Label("FocusAction",action);
            }
            Panel("PlacementHelpPanel",layout.Carrying);
            if(layout.Carrying) Label("PlacementHelp",layout.Hint);
            // 맥락 키 프롬프트만(오브젝트 볼 때만) — 상시 튜토리얼(kitchen.Guide)은 HUD에서 제거.
            Panel("Hint Panel",false); // World-anchored keycap replaces the persistent bottom help strip.
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                var item=bag.At(i);
                Panel("Highlight"+i,bag.Selected==i);
                Label("Item"+i,item && item.tray!=null && item.Quantity==0 ? $"{i+1} 빈 쟁반" : (i+1).ToString());
                if(slotIcons!=null && slotIcons[i]){ var sp=SlotIcon(item); slotIcons[i].sprite=sp; slotIcons[i].enabled=sp; }
            }
            counter.RefreshUI(this);
            tablet.RefreshUI(this);
            foreach(var entry in controls)
            {
                if(!entry.Value) continue;
                bool show=visible.Contains(entry.Key);
                if(entry.Value.activeSelf!=show) entry.Value.SetActive(show);
            }
            clicked=null;
        }
    }
}
