using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Oisiku;

namespace Oisiku.Boxes
{
    [RequireComponent(typeof(FiveBoxInventory))]
    public sealed class BoxBarUI : MonoBehaviour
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

#if UNITY_EDITOR
        // 편집모드 전용: Start의 런타임 HUD 생성을 지금(에디터에서) 실행해 Shop Canvas에 실제 자식으로 구워 넣는다.
        // 이렇게 저장하면 편집모드 하이어라키 = Play 결과(= "디버깅하면 UI가 달라짐" 해소).
        public void EditorAuthorHud()
        {
            bag = GetComponent<FiveBoxInventory>();
            counter = FindFirstObjectByType<TakeoutCounter>();
            if(!canvas || !counter){ Debug.LogError("[BoxBarUI] canvas/counter 없음 — HUD 작성 불가"); return; }
            EditorClearHud();
            panels.Clear(); labels.Clear(); controls.Clear();
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true)) panels[t.name]=t.gameObject;
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
                if(!IsUnderYummy(text.transform)) labels[text.name]=text;
            BuildSlotIcons();
            BuildTopHud();
        }
        void EditorClearHud()
        {
            foreach(var n in new[]{"Yummy Currency","Yummy Dishes","Yummy Steps","Yummy Tip"})
            {
                var tr = canvas.transform.Find(n);
                if(tr) DestroyImmediate(tr.gameObject);
            }
            // 옛 텍스트 바/힌트 제거(병합 잔재): 돈→우상단 칩, 포장진행→주문 티켓 배지, 하단 힌트바 삭제.
            foreach(var n in new[]{"Status Panel","Packing Panel","Hint Panel"})
            {
                var tr = FindDeep(canvas.transform, n); // 중첩(예: Hint Panel은 Inventory 밑)도 찾기
                if(tr) DestroyImmediate(tr.gameObject);
            }
            foreach(var img in canvas.GetComponentsInChildren<Image>(true))
                if(img && img.name.StartsWith("SlotIcon")) DestroyImmediate(img.gameObject);
        }
        static Transform FindDeep(Transform root, string name)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(t && t.name==name) return t;
            return null;
        }
#endif

        // 인벤토리 칸 글자 대신 아이템 아이콘을 띄운다(죽어보이지 않게).
        void BuildSlotIcons()
        {
            slotIcons = new Image[FiveBoxInventory.Capacity];
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                if(!labels.TryGetValue("Item"+i, out var lbl) || !lbl) continue;
                if(lbl.transform.parent is not RectTransform parent) continue;
                var img = NewImage("SlotIcon"+i, parent, null, Color.white);
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.14f,0.14f); rt.anchorMax = new Vector2(0.86f,0.84f);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                slotIcons[i] = img;
                lbl.transform.SetAsLastSibling(); // 번호를 아이콘 위로.
            }
        }

        // 아이콘 경로는 코드가 아니라 테이블 데이터(Icon 열)에서 가져온다.
        static Sprite LoadIcon(string path) => string.IsNullOrEmpty(path) ? null : Resources.Load<Sprite>(path);
        RiceCakeTable.Row RiceRow(int id)
        {
            if(riceTable==null) riceTable = TableManager.Instance?.GetTable<RiceCakeTable>();
            return riceTable?.GetData(id);
        }
        RiceIngredientTable.Row IngRow(int id)
        {
            if(ingTable==null) ingTable = TableManager.Instance?.GetTable<RiceIngredientTable>();
            return ingTable?.GetData(id);
        }
        Sprite MenuSprite(RiceCakeTable.Row r) => r==null ? null : LoadIcon(r.Icon);
        Sprite MenuSprite(int id) => MenuSprite(RiceRow(id));
        Sprite IngSprite(int id) => LoadIcon(IngRow(id)?.Icon);

        Sprite SlotIcon(CarryBox box)
        {
            if(!box || (box.tray!=null && box.Quantity==0)) return null;
            var id = box.itemId;
            if(string.IsNullOrEmpty(id)) return null;
            if(id.StartsWith("rice:") && int.TryParse(id.Substring(5), out var d)) return MenuSprite(d);
            if(id.StartsWith("raw:") && int.TryParse(id.Substring(4), out var g)) return IngSprite(g);
            return null;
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
        internal void Panel(string key,bool show)
        {
            if(panels.TryGetValue(key, out var go) && go && go.activeSelf!=show) go.SetActive(show);
        }

        // 좌상단 요리카드(설기 아이콘+이름+재료) · 우상단 재화 칩을 런타임에 구성한다(DESIGN 토큰).
        static readonly Color Hanji = new Color(0.984f,0.957f,0.890f,0.82f); // 한지 반투명
        static readonly Color Ink   = new Color(0.180f,0.275f,0.329f,1f);    // 먹 남청
        static readonly Color Ink2  = new Color(0.294f,0.369f,0.408f,1f);    // 보조
        static readonly Color Chija = new Color(0.780f,0.604f,0.235f,1f);    // 단청 치자(금화)
        void BuildTopHud()
        {
            var root = canvas.transform as RectTransform;
            if(!root) return;
            var rounded = RoundedSprite();
            var useFont = font ? font : counter.font;
            hudFont = useFont;

            // 기존 전폭 Status 바 숨김(배경 이미지 + 텍스트).
            if(labels.TryGetValue("Status", out var st) && st)
            {
                st.gameObject.SetActive(false);
                var pimg = st.transform.parent ? st.transform.parent.GetComponent<Image>() : null;
                if(pimg) pimg.enabled=false;
            }

            // 우상단 재화 칩 — 코인 + "N냥"만(글자 '재화' 없음).
            var chip = NewPanel("Yummy Currency", root, rounded, Hanji);
            currencyChip = chip.rectTransform;
            currencyChip.anchorMin = currencyChip.anchorMax = new Vector2(1,1); currencyChip.pivot = new Vector2(1,1);
            currencyChip.anchoredPosition = new Vector2(-24,-24); currencyChip.sizeDelta = new Vector2(210,64);
            var coin = NewImage("Coin", currencyChip, Resources.Load<Sprite>("MenuArt/coin"), Color.white);
            coinRt = coin.rectTransform;
            coinRt.anchorMin = coinRt.anchorMax = new Vector2(0,0.5f); coinRt.pivot = new Vector2(0.5f,0.5f);
            coinRt.anchoredPosition = new Vector2(32,0); coinRt.sizeDelta = new Vector2(40,40);
            currencyLabel = NewText("Currency", currencyChip, useFont, Ink, 28, TextAnchor.MiddleCenter);
            var lrt = currencyLabel.rectTransform;
            lrt.anchorMin = new Vector2(0,0); lrt.anchorMax = new Vector2(1,1);
            lrt.offsetMin = new Vector2(60,0); lrt.offsetMax = new Vector2(-16,0);
            currencyLabel.text = "0냥";

            // 좌상단 주문 티켓 컨테이너 — 계산대에 들어온 주문만 동적으로 채운다.
            dishRow = new GameObject("Yummy Dishes", typeof(RectTransform)).GetComponent<RectTransform>();
            dishRow.SetParent(root, false);
            dishRow.anchorMin = dishRow.anchorMax = new Vector2(0,1); dishRow.pivot = new Vector2(0,1);
            dishRow.anchoredPosition = Vector2.zero; dishRow.sizeDelta = Vector2.zero;

            // 추적 요리의 조리 단계 띠 — 요리카드 아래, 클릭 시 순차로 나타남.
            stepStrip = new GameObject("Yummy Steps", typeof(RectTransform)).GetComponent<RectTransform>();
            stepStrip.SetParent(root, false);
            stepStrip.anchorMin = stepStrip.anchorMax = new Vector2(0,1); stepStrip.pivot = new Vector2(0,1);
            stepStrip.anchoredPosition = new Vector2(24f, -(24f+CardH+14f)); stepStrip.sizeDelta = Vector2.zero;
            stepStrip.gameObject.SetActive(false);

            // 재료 이름 툴팁 — 마우스를 올릴 때만 뜬다.
            var tipPanel = NewPanel("Yummy Tip", root, rounded, Hanji);
            tipGo = tipPanel.gameObject; tipRt = tipPanel.rectTransform;
            tipRt.anchorMin = tipRt.anchorMax = new Vector2(0,0); tipRt.pivot = new Vector2(0.5f,0f);
            tipRt.sizeDelta = new Vector2(80f,34f);
            tip = NewText("TipText", tipRt, useFont, Ink, 22, TextAnchor.MiddleCenter);
            var tiprt = tip.rectTransform; tiprt.anchorMin = Vector2.zero; tiprt.anchorMax = Vector2.one;
            tiprt.offsetMin = new Vector2(12,0); tiprt.offsetMax = new Vector2(-12,0);
            tipGo.SetActive(false);

            BuildKeyHint(root, useFont);
            RefreshDishCards();
        }

        // 상호작용 키 아이콘 컨테이너(키캡 + 마우스) — 스프라이트는 절차적이라 런타임에 채운다.
        void BuildKeyHint(RectTransform root, Font useFont)
        {
            keyHintGo = new GameObject("Yummy KeyHint", typeof(RectTransform));
            keyHintRt = keyHintGo.GetComponent<RectTransform>();
            keyHintRt.SetParent(root, false);
            keyHintRt.pivot = new Vector2(0.5f,0.5f); keyHintRt.sizeDelta = new Vector2(48,48);
            keyHintCap = NewImage("KeyCap", keyHintRt, null, new Color(0.12f,0.14f,0.17f,0.92f));
            keyHintCap.type = Image.Type.Sliced; keyHintCap.preserveAspect = false; Stretch(keyHintCap.rectTransform);
            keyHintLabel = NewText("KeyCapText", keyHintRt, useFont, Color.white, 26, TextAnchor.MiddleCenter);
            keyHintLabel.fontStyle = FontStyle.Bold; Stretch(keyHintLabel.rectTransform);
            keyHintMouse = NewImage("KeyMouse", keyHintRt, null, Color.white);
            keyHintMouse.preserveAspect = true; Stretch(keyHintMouse.rectTransform);
            keyHintGo.SetActive(false);
        }
        static void Stretch(RectTransform rt){ rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one; rt.offsetMin=Vector2.zero; rt.offsetMax=Vector2.zero; }

        // 계산대 대기열에 들어온 주문을, 주문 하나당 아이콘 카드 1장으로 좌상단에 깐다(주문 변동 시에만 재구성).
        void RefreshDishCards()
        {
            if(!dishRow) return;
            var orders = counter ? counter.OrderedRows() : null;
            string badge = counter ? counter.FrontPackBadge() : null;
            var sb = new System.Text.StringBuilder();
            if(orders!=null) foreach(var row in orders) sb.Append(row.ID).Append(',');
            sb.Append('|').Append(badge); // 포장 진행이 바뀌면 티켓 재구성
            float hudWidth = ((RectTransform)canvas.transform).rect.width;
            sb.Append('|').Append(Mathf.RoundToInt(hudWidth));
            string sig = sb.ToString();
            if(sig==dishSig) return;
            dishSig = sig;

            RiceCakeTable.Row trackedRow = null;
            if(orders!=null) foreach(var row in orders) if(row.ID==trackedId){ trackedRow = row; break; }
            if(trackedId!=0 && trackedRow==null) trackedId = 0; // 주문 목록에서 빠지면 추적 해제

            HideTip();
            // Clip the horizontal order strip before the wallet.
            if(!dishContent)
            {
                dishRow.anchorMin = dishRow.anchorMax = new Vector2(0,1);
                dishRow.pivot = new Vector2(0,1);
                dishRow.anchoredPosition = new Vector2(24,-24);
                var mask = dishRow.gameObject.AddComponent<RectMask2D>();
                var hit = dishRow.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;
                dishScroll = dishRow.gameObject.AddComponent<ScrollRect>();
                dishScroll.viewport = dishRow;
                dishScroll.horizontal = true;
                dishScroll.vertical = false;
                dishContent = new GameObject("Order Content", typeof(RectTransform)).GetComponent<RectTransform>();
                dishContent.SetParent(dishRow, false);
                dishContent.anchorMin = dishContent.anchorMax = new Vector2(0,1);
                dishContent.pivot = new Vector2(0,1);
                dishContent.anchoredPosition = Vector2.zero;
                dishScroll.content = dishContent;
            }
            float limit = hudWidth - (currencyChip ? currencyChip.rect.width + 48f : 260f) - 24f;
            float viewportWidth = Mathf.Max(1f, limit);
            dishRow.sizeDelta = new Vector2(viewportWidth, CardH + 12f);
            for(int i=dishContent.childCount-1;i>=0;i--)
            {
                var old = dishContent.GetChild(i).gameObject;
                old.SetActive(false);
                if(Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }
            var rounded = RoundedSprite();
            float x = 0f; int idx = 0;
            if(orders!=null) foreach(var row in orders)
            {
                BuildDishCard(row, rounded, ref x, idx==0?badge:null, -8f);
                idx++;
            }
            dishContent.sizeDelta = new Vector2(Mathf.Max(0f,x-CardGap), CardH + 12f);
            if(x <= viewportWidth) dishScroll.horizontalNormalizedPosition = 0f;
            if(stepStrip) stepStrip.anchoredPosition = new Vector2(24f, -(24f+CardH+16f));
            BuildStepStrip(trackedRow);
        }

        static float CardWidth(RiceCakeTable.Row r) =>
            CardPad*2 + DishSize + 12f + IngSize + IngGap + QuantityWidth;

        // Exact equivalents of the inventory pack size, reduced to a fraction when needed.
        static string PackQuantity(int grams, int packGrams)
        {
            if(grams <= 0 || packGrams <= 0) return "—";
            int a=grams, b=packGrams;
            while(b!=0){ int remainder=a%b; a=b; b=remainder; }
            int numerator=grams/a, denominator=packGrams/a;
            return denominator==1 ? numerator+"팩" : numerator+"/"+denominator+"팩";
        }

        void BuildDishCard(RiceCakeTable.Row r, Sprite rounded, ref float x, string badge, float y)
        {
            var ids = r.GramsPerTray!=null ? new List<int>(r.GramsPerTray.Keys) : new List<int>();
            ids.Sort();
            float cardW = CardWidth(r);

            var card = NewPanel("Dish "+r.ID, dishContent, rounded, Hanji);
            card.raycastTarget = true;                                   // 클릭으로 추적
            card.color = (r.ID==trackedId) ? new Color(1f,0.90f,0.72f) : Color.white; // 추적 중 강조
            int capRid = r.ID;
            OnPointer(card.gameObject, EventTriggerType.PointerClick, _=>ToggleTrack(capRid));
            ForwardScroll(card.gameObject);
            var dr = card.rectTransform;
            dr.anchorMin = dr.anchorMax = new Vector2(0,1); dr.pivot = new Vector2(0,1);
            dr.anchoredPosition = new Vector2(x, y); dr.sizeDelta = new Vector2(cardW, CardH);
            x += cardW + CardGap;

            var icon = NewImage("DishIcon", dr, MenuSprite(r), Color.white);
            var it = icon.rectTransform;
            it.anchorMin = it.anchorMax = new Vector2(0,0.5f); it.pivot = new Vector2(0,0.5f);
            it.anchoredPosition = new Vector2(CardPad, 0); it.sizeDelta = new Vector2(DishSize, DishSize);

            float ix = CardPad + DishSize + 12f;
            float rowHeight = IngSize + IngGap;
            float listHeight = ids.Count*rowHeight - IngGap;
            float top = (CardH-listHeight)*0.5f;
            foreach(var id in ids)
            {
                var ic = NewImage("Ing"+id, dr, IngSprite(id), Color.white);
                ic.raycastTarget = true;
                int capId = id;
                OnPointer(ic.gameObject, EventTriggerType.PointerEnter, _=>ShowTip(IngName(capId), ic.rectTransform));
                OnPointer(ic.gameObject, EventTriggerType.PointerExit, _=>HideTip());
                OnPointer(ic.gameObject, EventTriggerType.PointerClick, _=>ToggleTrack(capRid));
                ForwardScroll(ic.gameObject);
                var irt = ic.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0,1); irt.pivot = new Vector2(0,1);
                irt.anchoredPosition = new Vector2(ix, -top); irt.sizeDelta = new Vector2(IngSize, IngSize);
                var qty = NewText("Quantity", dr, hudFont, Ink, 16, TextAnchor.MiddleLeft);
                qty.rectTransform.anchorMin = qty.rectTransform.anchorMax = new Vector2(0,1);
                qty.rectTransform.pivot = new Vector2(0,1);
                qty.rectTransform.anchoredPosition = new Vector2(ix+IngSize+IngGap, -top);
                qty.rectTransform.sizeDelta = new Vector2(QuantityWidth, IngSize);
                qty.resizeTextForBestFit = true;
                qty.resizeTextMinSize = 10; qty.resizeTextMaxSize = 16;
                var ingredient = IngRow(id);
                qty.text = PackQuantity(r.GramsPerTray[id], ingredient!=null ? ingredient.PackGrams : 0);
                top += rowHeight;
            }

            // 포장 진행 배지(맨 앞 주문만) — 옛 텍스트 바 대신 티켓 우상단 모서리에.
            if(!string.IsNullOrEmpty(badge))
            {
                var bchip = NewPanel("Badge", dr, rounded, Hanji);
                var bt = NewText("BadgeT", bchip.rectTransform, hudFont, Ink, 18, TextAnchor.MiddleCenter);
                bt.text = badge;
                var btr = bt.rectTransform; btr.anchorMin = Vector2.zero; btr.anchorMax = Vector2.one;
                btr.offsetMin = new Vector2(8,2); btr.offsetMax = new Vector2(-8,-2);
                var brt = bchip.rectTransform;
                brt.anchorMin = brt.anchorMax = new Vector2(0,0); brt.pivot = new Vector2(0,0);
                brt.sizeDelta = new Vector2(bt.preferredWidth + 18f, 26f);
                brt.anchoredPosition = new Vector2(CardPad, CardPad);
            }
        }
        // 포인터 이벤트(진입/이탈/클릭)를 런타임에 붙인다.
        static void OnPointer(GameObject go, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> cb)
        {
            var trig = go.GetComponent<EventTrigger>(); if(!trig) trig = go.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry{ eventID = type };
            e.callback.AddListener(cb);
            trig.triggers.Add(e);
        }
        // EventTrigger consumes drag and scroll events on the card and its icons.
        void ForwardScroll(GameObject go)
        {
            OnPointer(go, EventTriggerType.InitializePotentialDrag, e=>dishScroll.OnInitializePotentialDrag((PointerEventData)e));
            OnPointer(go, EventTriggerType.BeginDrag, e=>dishScroll.OnBeginDrag((PointerEventData)e));
            OnPointer(go, EventTriggerType.Drag, e=>dishScroll.OnDrag((PointerEventData)e));
            OnPointer(go, EventTriggerType.EndDrag, e=>dishScroll.OnEndDrag((PointerEventData)e));
            OnPointer(go, EventTriggerType.Scroll, e=>dishScroll.OnScroll((PointerEventData)e));
        }
        void ToggleTrack(int id)
        {
            trackedId = (trackedId==id) ? 0 : id; // 같은 요리 다시 누르면 추적 해제
            dishSig = ""; RefreshDishCards();
        }
        void ShowTip(string name, RectTransform near)
        {
            if(!tip || string.IsNullOrEmpty(name)) return;
            tip.text = name;
            tipRt.sizeDelta = new Vector2(tip.preferredWidth + 24f, 34f);
            tipRt.position = near.position + new Vector3(0f, IngSize*0.6f + 10f, 0f);
            tipGo.SetActive(true);
        }
        void HideTip(){ if(tipGo) tipGo.SetActive(false); }
        string IngName(int id)
        {
            if(ingTable==null) ingTable = TableManager.Instance?.GetTable<RiceIngredientTable>();
            var row = ingTable?.GetData(id);
            return row!=null ? row.Name : "";
        }
        static string StepName(SeolgiCooking.Step s) => s switch
        {
            SeolgiCooking.Step.GrindMugwort => "쑥 빻기",
            SeolgiCooking.Step.RemoveStems => "꼭지 떼기",
            SeolgiCooking.Step.BlendStrawberries => "딸기 갈기",
            SeolgiCooking.Step.MixFlour => "반죽",
            SeolgiCooking.Step.FillSteamer => "찜기 안치기",
            SeolgiCooking.Step.StackSugar => "설탕 켜켜이",
            SeolgiCooking.Step.Slice => "썰기",
            SeolgiCooking.Step.TopPizza => "토핑 얹기",
            SeolgiCooking.Step.Bake => "굽기",
            SeolgiCooking.Step.팥앙금 => "가스레인지 · 팥앙금",
            SeolgiCooking.Step.떡빚기 => "절단대 · 떡 빚기",
            _ => s.ToString()
        };
        // 추적 요리의 조리 단계를 순서대로 칩으로 깔아 둔다(처음엔 숨김 → 순차 표시).
        void BuildStepStrip(RiceCakeTable.Row row)
        {
            if(!stepStrip) return;
            if(row == lastStepRecipe) return;
            lastStepRecipe = row;
            for(int i=stepStrip.childCount-1;i>=0;i--)
            {
                var old=stepStrip.GetChild(i).gameObject;
                old.SetActive(false);
                if(Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }
            stepsShown = 0; nextStep = 0f;
            if(row==null || row.Steps==null || row.Steps.Length==0){ stepStrip.gameObject.SetActive(false); return; }
            stepStrip.gameObject.SetActive(true);
            var rounded = RoundedSprite();
            float x = 0f;
            foreach(var step in row.Steps)
            {
                var chip = NewPanel("Step", stepStrip, rounded, Hanji);
                var crt = chip.rectTransform;
                crt.anchorMin = crt.anchorMax = new Vector2(0,1); crt.pivot = new Vector2(0,1);
                var t = NewText("T", crt, hudFont, Ink, 20, TextAnchor.MiddleCenter);
                t.text = StepName(step);
                var trt = t.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                float w = t.preferredWidth + 24f;
                crt.anchoredPosition = new Vector2(x, 0f); crt.sizeDelta = new Vector2(w, 38f);
                x += w + 8f;
                chip.gameObject.SetActive(false); // 순차로 켜진다
            }
        }
        static Sprite roundedSprite;
        static Sprite RoundedSprite()
        {
            if(roundedSprite) return roundedSprite;
            const int s=48, r=14;
            var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<s;y++) for(int x=0;x<s;x++)
            {
                float dx=Mathf.Max(r-x, x-(s-1-r), 0f);
                float dy=Mathf.Max(r-y, y-(s-1-r), 0f);
                float a = (dx==0f||dy==0f) ? 1f : Mathf.Clamp01(r-Mathf.Sqrt(dx*dx+dy*dy)+0.5f);
                tex.SetPixel(x,y,new Color(1f,1f,1f,a));
            }
            tex.Apply();
            roundedSprite=Sprite.Create(tex,new Rect(0,0,s,s),new Vector2(0.5f,0.5f),100f,0,SpriteMeshType.FullRect,new Vector4(r,r,r,r));
            return roundedSprite;
        }
        Image NewPanel(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = HanjiPanel(); img.type = Image.Type.Sliced; img.color = Color.white; img.raycastTarget = false;
            // 드롭섀도로 떠 있는 종이 카드 느낌(깊이).
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.07f,0.09f,0.11f,0.34f);
            sh.effectDistance = new Vector2(0f,-5f);
            return img;
        }

        // 절차적 한지 패널 스프라이트: 섬유 질감 + 안쪽 음영 + 먹 남청 잉크 테두리, 9-slice.
        static Sprite hanjiSprite;
        static float Hash(float x,float y){ float v=Mathf.Sin(x*12.9898f+y*78.233f)*43758.5453f; return v-Mathf.Floor(v); }
        static Sprite HanjiPanel()
        {
            if(hanjiSprite) return hanjiSprite;
            hanjiSprite = Resources.Load<Sprite>("UI/hanji_panel"); // 구운 고품질 애셋 우선.
            if(hanjiSprite) return hanjiSprite;
            const int s=128; const float r=26f, bw=2.5f, half=s/2f;
            var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear};
            var baseC=new Color(0.984f,0.957f,0.890f);
            var ink=new Color(0.180f,0.275f,0.329f);
            for(int y=0;y<s;y++) for(int x=0;x<s;x++)
            {
                float px=x+0.5f-half, py=y+0.5f-half;
                float dx=Mathf.Abs(px)-(half-r), dy=Mathf.Abs(py)-(half-r);
                float ox=Mathf.Max(dx,0f), oy=Mathf.Max(dy,0f);
                float dist=Mathf.Sqrt(ox*ox+oy*oy)+Mathf.Min(Mathf.Max(dx,dy),0f)-r; // <0 안쪽
                float cov=Mathf.Clamp01(0.5f-dist);
                if(cov<=0f){ tex.SetPixel(x,y,new Color(0,0,0,0)); continue; }
                // 한지 섬유 질감: 미세 값 노이즈 + 가로 섬유결.
                float n=(Hash(x*0.37f,y*0.21f)-0.5f)*0.05f;
                float fiber=Mathf.Sin(y*0.6f+Hash(y*0.9f,3.1f)*6.2831f)*0.012f;
                float t=n+fiber;
                var col=new Color(baseC.r+t, baseC.g+t, baseC.b+t*0.8f);
                // 안쪽 가장자리 음영(깊이).
                float inner=Mathf.Clamp01((-dist-bw)/14f);
                float shade=Mathf.Lerp(0.88f,1f,inner);
                col=new Color(col.r*shade, col.g*shade, col.b*shade);
                // 먹 남청 잉크 테두리(바깥쪽으로 짙어짐).
                float border=Mathf.Clamp01((dist+bw*1.6f)/(bw*1.6f))*cov;
                col=Color.Lerp(col, ink, border*border*0.8f);
                tex.SetPixel(x,y,new Color(col.r,col.g,col.b, cov*0.9f));
            }
            tex.Apply();
            hanjiSprite=Sprite.Create(tex,new Rect(0,0,s,s),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(r,r,r,r));
            return hanjiSprite;
        }
        Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false; img.preserveAspect = true;
            if(!sprite) img.enabled = false;
            return img;
        }
        Text NewText(string name, RectTransform parent, Font f, Color color, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = f; t.fontSize = size; t.color = color; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
        // 칩에 생기: 코인 미세 흔들림(항상) + 금액 변동 시 톡 튀는 팝.
        void AnimateCurrency()
        {
            float dt = Time.unscaledDeltaTime;
            if(currencyChip)
            {
                curPunch = Mathf.MoveTowards(curPunch, 0f, dt*3f);
                float s = 1f + 0.12f*curPunch*curPunch;
                currencyChip.localScale = new Vector3(s, s, 1f);
            }
            if(coinRt)
            {
                coinPhase += dt*2.2f;
                coinRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(coinPhase)*8f);
                coinRt.localScale = Vector3.one*(1f + 0.05f*Mathf.Sin(coinPhase*1.3f));
            }
        }

        // 상호작용 키 아이콘을 대상(조준 지점) 바로 위에 띄운다. 키보드=키캡, 마우스=마우스 아이콘.
        void UpdateKeyHint()
        {
            if(!keyHintGo) return;
            var cam = input ? input.view : null;
            if(!cam || input==null || !input.HasHint){ if(keyHintGo.activeSelf) keyHintGo.SetActive(false); return; }
            var sp = cam.WorldToScreenPoint(input.HintPoint);
            if(sp.z <= 0f){ if(keyHintGo.activeSelf) keyHintGo.SetActive(false); return; }
            var parent = (RectTransform)keyHintRt.parent;
            var eventCamera = canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, eventCamera, out var point);
            point.y += 64f; // --space-16 in Canvas units: consistent clearance at different resolutions.
            var half = keyHintRt.sizeDelta * .5f;
            point.x = Mathf.Clamp(point.x, parent.rect.xMin+half.x+12, parent.rect.xMax-half.x-12);
            point.y = Mathf.Clamp(point.y, parent.rect.yMin+half.y+12, parent.rect.yMax-half.y-12);
            keyHintRt.localPosition = new Vector3(point.x,point.y,0f);
            string k = input.HintKey;
            bool mouse = (k=="LMB" || k=="RMB");
            if(mouse)
            {
                if(keyHintCap) keyHintCap.enabled=false;
                if(keyHintLabel) keyHintLabel.enabled=false;
                if(keyHintMouse){ keyHintMouse.sprite = MouseSprite(k=="RMB"); keyHintMouse.enabled=true; }
            }
            else
            {
                if(keyHintMouse) keyHintMouse.enabled=false;
                if(keyHintCap){ keyHintCap.sprite = RoundedSprite(); keyHintCap.type = Image.Type.Sliced; keyHintCap.enabled=true; }
                if(keyHintLabel){ keyHintLabel.enabled=true; keyHintLabel.text=k; }
            }
            if(!keyHintGo.activeSelf) keyHintGo.SetActive(true);
        }
        // 절차적 마우스 아이콘(좌/우 버튼 강조). 절차 스프라이트라 런타임 전용·캐시.
        static readonly Sprite[] mouseSprites = new Sprite[2];
        static Sprite MouseSprite(bool right)
        {
            int idx = right?1:0;
            if(mouseSprites[idx]) return mouseSprites[idx];
            const int w=52,h=72;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var clear=new Color(0,0,0,0);
            var bodyC=new Color(0.12f,0.14f,0.17f,0.95f);
            var lineC=new Color(0.70f,0.74f,0.78f,1f);
            var accent=new Color(0.86f,0.72f,0.30f,1f);
            float cx=(w-1)/2f, cy=(h-1)/2f, rx=w/2f-1f, ry=h/2f-1f;
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                float nx=(x-cx)/rx, ny=(y-cy)/ry, d=nx*nx+ny*ny;
                if(d>1f){ tex.SetPixel(x,y,clear); continue; }
                Color col=bodyC;
                bool topHalf = y > cy+2f;
                if(topHalf && (right ? x>cx : x<cx)) col=accent;        // 눌리는 버튼 강조
                if(topHalf && Mathf.Abs(x-cx)<1.3f) col=lineC;          // 버튼 구분선
                if(Mathf.Abs(y-cy)<1.0f) col=lineC;                     // 허리선
                if(d>0.84f) col=lineC;                                  // 외곽선
                tex.SetPixel(x,y,col);
            }
            tex.Apply();
            mouseSprites[idx]=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(0.5f,0.5f),100f);
            return mouseSprites[idx];
        }
        void LateUpdate()
        {
            if(Time.unscaledTime>=nextDish){ nextDish=Time.unscaledTime+0.4f; RefreshDishCards(); }
            AnimateCurrency();
            UpdateKeyHint();
            if(stepStrip && stepStrip.gameObject.activeSelf && stepsShown<stepStrip.childCount && Time.unscaledTime>=nextStep)
            { stepStrip.GetChild(stepsShown).gameObject.SetActive(true); stepsShown++; nextStep=Time.unscaledTime+0.22f; }
            visible.Clear();
            Panel("Inventory",!input.blocked || layout.Carrying);
            Label("Aim","+");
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
