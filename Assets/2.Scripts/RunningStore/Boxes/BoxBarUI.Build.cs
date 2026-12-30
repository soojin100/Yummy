using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Oisiku;

namespace Oisiku.Boxes
{
    public sealed partial class BoxBarUI
    {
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
            SeolgiCooking.Step.MakeRedBeanPaste => "가스레인지 · 팥앙금",
            SeolgiCooking.Step.ShapeRiceCake => "절단대 · 떡 빚기",
            // 추가: 한정선 작업대와 조작 안내
            SeolgiCooking.Step.MixWrapperDough => "딸기 손질대 · 반죽",
            SeolgiCooking.Step.BakeWrapper => "오븐 · 찹쌀피 익히기",
            SeolgiCooking.Step.KneadAndFlattenWrapper => "딸기 손질대 · 치대고 펴기",
            // 추가: 조각 케이크 작업 순서를 한국어로 표시한다.
            SeolgiCooking.Step.MixBerryCream => "딸기 손질대 · 딸기 크림치즈 섞기",
            SeolgiCooking.Step.AssembleCake => "절단대 · 틀 채우기와 딸기 장식",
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
    }
}
