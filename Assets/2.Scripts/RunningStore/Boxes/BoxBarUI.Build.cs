using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Oisiku;

namespace Oisiku.Boxes
{
    public sealed partial class BoxBarUI
    {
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
        Sprite MenuSprite(int id)
        {
            var sprite=MenuSprite(RiceRow(id));
            return sprite ? sprite : LoadIcon("MenuArt/"+id);
        }
        Sprite IngSprite(int id)
        {
            var sprite=LoadIcon(IngRow(id)?.Icon);
            return sprite ? sprite : LoadIcon("MenuArt/ing_"+id);
        }

        static bool TryLegacyRiceId(string value,out int id)
        {
            id=0;
            if(string.IsNullOrWhiteSpace(value)) return false;
            if(value=="white" || value=="seolgi_kit" || value=="rice_001") {id=1001;return true;}
            if(value.StartsWith("rice_",System.StringComparison.OrdinalIgnoreCase))
                return int.TryParse(value.Substring(5),out id) && (id<100 ? (id+=1000)>0 : true);
            return false;
        }

        Sprite SlotIcon(CarryBox box)
        {
            if(!box || (box.tray!=null && box.Quantity==0)) return null;
            var id = box.itemId;
            if(!string.IsNullOrEmpty(id))
            {
                if(id.StartsWith("rice:") && int.TryParse(id.Substring(5), out var d))
                    return MenuSprite(d);
                if(id.StartsWith("raw:") && int.TryParse(id.Substring(4), out var g))
                    return IngSprite(g);
                if(TryLegacyRiceId(id,out var legacy))
                    return MenuSprite(legacy);
            }
            // 배송 상자(seolgi_kit)와 기존 디버그/세이브 데이터의 레거시 ID도
            // 슬롯에서 빈칸으로 보이지 않게 한다. 테이블 아이콘을 우선하고,
            // ID가 없는 경우에만 종류별 대표 아이콘을 사용한다.
            if(box.kind==BoxKind.Ingredient) return LoadIcon("MenuArt/ing_1");
            if(box.kind==BoxKind.Food) return LoadIcon("MenuArt/1001");
            return LoadIcon("FurnitureIcons/BoxStand");
        }
        // 좌상단 요리카드(설기 아이콘+이름+재료) · 우상단 재화 칩을 런타임에 구성한다(DESIGN 토큰).
        // RiceShop HUD는 게임 월드가 살아 보이도록 흑/회색 반투명만 사용한다.
        // 아이콘 원본의 색은 유지하되, 패널·문자·상태 표현은 무채색으로 통일한다.
        static readonly Color Hanji = new Color(0.055f,0.065f,0.075f,0.88f);
        static readonly Color Ink   = new Color(0.96f,0.97f,0.98f,1f);
        static readonly Color Ink2  = new Color(0.67f,0.70f,0.74f,1f);
        static readonly Color Chija = new Color(0.86f,0.88f,0.91f,1f);
        static void Stretch(RectTransform rt){ rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one; rt.offsetMin=Vector2.zero; rt.offsetMax=Vector2.zero; }

        // 계산대 대기열에 들어온 주문을, 주문 하나당 아이콘 카드 1장으로 좌상단에 깐다(주문 변동 시에만 재구성).
        void RefreshDishCards()
        {
            if(!dishRow) return;
            var orders = counter ? counter.OrderedRows() : null;
            // 주문 대기열이 비어 있어도 현재 V로 선택된 레시피를 추적 카드로
            // 보여준다. 발표 시작 직후에도 좌상단 UI가 비어 있지 않아야 한다.
            var displayRows = orders != null ? new List<RiceCakeTable.Row>(orders) : new List<RiceCakeTable.Row>();
            var currentRecipe = counter && counter.kitchen ? counter.kitchen.Current : null;
            if(displayRows.Count == 0 && currentRecipe != null)
                displayRows.Add(currentRecipe);
            string badge = counter ? counter.FrontPackBadge() : null;
            var sb = new System.Text.StringBuilder();
            foreach(var row in displayRows) sb.Append(row.ID).Append(',');
            sb.Append('|').Append(badge); // 포장 진행이 바뀌면 티켓 재구성
            sb.Append('|').Append(currentRecipe != null ? currentRecipe.ID : 0);
            sb.Append('|').Append(counter && counter.kitchen && counter.kitchen.cooking && counter.kitchen.cooking.IsCooking
                ? counter.kitchen.CurrentStep.ToString() : "idle");
            float hudWidth = ((RectTransform)canvas.transform).rect.width;
            sb.Append('|').Append(Mathf.RoundToInt(hudWidth));
            string sig = sb.ToString();
            if(sig==dishSig) return;
            dishSig = sig;

            RiceCakeTable.Row trackedRow = null;
            foreach(var row in displayRows) if(row.ID==trackedId){ trackedRow = row; break; }
            if(trackedRow==null && displayRows.Count>0)
            {
                trackedRow = displayRows[0];
                trackedId = trackedRow.ID;
            }

            HideTip();
            // Clip the horizontal order strip before the wallet.
            if(!dishContent)
            {
                dishRow.anchorMin = dishRow.anchorMax = new Vector2(0,1);
                dishRow.pivot = new Vector2(0,1);
                dishRow.anchoredPosition = new Vector2(24,-24);
                var hit = dishRow.GetComponent<Image>();
                if(!hit) hit = dishRow.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;
                if(!dishRow.GetComponent<RectMask2D>())
                    dishRow.gameObject.AddComponent<RectMask2D>();
                dishScroll = dishRow.GetComponent<ScrollRect>();
                if(!dishScroll) dishScroll = dishRow.gameObject.AddComponent<ScrollRect>();
                dishScroll.viewport = dishRow;
                // Long recipes remain reachable by horizontal drag instead of being
                // silently clipped behind the order viewport.
                dishScroll.horizontal = true;
                dishScroll.vertical = true;
                dishScroll.movementType = ScrollRect.MovementType.Clamped;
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
            foreach(var row in displayRows)
            {
                BuildDishCard(row, rounded, ref x, idx==0?badge:null, -8f-idx*(CardH+CardGap));
                idx++;
            }
            var listHeight=Mathf.Max(CardH+12f, idx*(CardH+CardGap)+4f);
            dishRow.sizeDelta = new Vector2(viewportWidth, Mathf.Min(listHeight, CardH*3f+CardGap*2f+12f));
            dishContent.sizeDelta = new Vector2(Mathf.Max(viewportWidth, x), listHeight);
            dishScroll.verticalNormalizedPosition = 1f;
            dishScroll.horizontalNormalizedPosition = 0f;
            // 과제3: 조리 단계 HUD는 화면 하단 중앙 고정(씬/프리팹에 authored된 anchor를 따름) — 여기서 재배치하지 않음.
            BuildStepStrip(trackedRow);
        }

        // 한 주문 카드: [요리 아이콘] [재료 아이콘+수량] [재료 아이콘+수량] ...
        // 재료를 세로로 쌓지 않아 카드가 읽는 방향(왼쪽→오른쪽)과 주문 흐름이 일치한다.
        const float IngredientCellW = 76f;
        static readonly Color RecipeCardBg = new Color(0.015f,0.015f,0.020f,0.94f);
        static readonly Color RecipeCardSelected = new Color(0.14f,0.15f,0.17f,0.96f);
        static float CardWidth(RiceCakeTable.Row r)
        {
            int count = r != null && r.GramsPerTray != null ? r.GramsPerTray.Count : 0;
            return Mathf.Max(360f, CardPad*2 + DishSize + 16f + Mathf.Max(1,count)*IngredientCellW);
        }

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
            float cardW = CardWidth(r);

            var card = NewPanel("Dish "+r.ID, dishContent, rounded, RecipeCardBg);
            card.raycastTarget = true;                                   // 클릭으로 추적
            card.color = (r.ID==trackedId) ? RecipeCardSelected : RecipeCardBg; // 추적 중 강조
            int capRid = r.ID;
            OnPointer(card.gameObject, EventTriggerType.PointerClick, _=>ToggleTrack(capRid));
            ForwardScroll(card.gameObject);
            RegisterPressEffect(card.gameObject, card.gameObject.GetComponent<EventTrigger>());
            var dr = card.rectTransform;
            dr.anchorMin = dr.anchorMax = new Vector2(0,1); dr.pivot = new Vector2(0,1);
            dr.anchoredPosition = new Vector2(0f, y); dr.sizeDelta = new Vector2(cardW, CardH);
            x = Mathf.Max(x, cardW);

            var icon = NewImage("DishIcon", dr, MenuSprite(r), Color.white);
            var it = icon.rectTransform;
            it.anchorMin = it.anchorMax = new Vector2(0,0.5f); it.pivot = new Vector2(0,0.5f);
            it.anchoredPosition = new Vector2(CardPad, 0); it.sizeDelta = new Vector2(DishSize, DishSize);

            // 요리 아이콘 바로 아래에 메뉴 전환 키를 고정한다.
            var menuKey = NewPanel("MenuSwitchKey", dr, rounded, new Color(0.12f,0.12f,0.13f,0.96f));
            var mkr = menuKey.rectTransform;
            mkr.anchorMin = mkr.anchorMax = new Vector2(0,0.5f); mkr.pivot = new Vector2(0.5f,0.5f);
            mkr.anchoredPosition = new Vector2(CardPad + DishSize * 0.5f, -43f); mkr.sizeDelta = new Vector2(26f,22f);
            var mkText = NewText("Key", mkr, hudFont, Color.white, 12, TextAnchor.MiddleCenter);
            mkText.text = "V";
            mkText.rectTransform.anchorMin = Vector2.zero; mkText.rectTransform.anchorMax = Vector2.one;
            mkText.rectTransform.offsetMin = Vector2.zero; mkText.rectTransform.offsetMax = Vector2.zero;
            var menuLabel = NewText("MenuSwitchLabel", dr, hudFont, new Color(0.78f,0.78f,0.80f,1f), 11, TextAnchor.MiddleLeft);
            menuLabel.text = "메뉴 전환";
            var mlr = menuLabel.rectTransform;
            mlr.anchorMin = mlr.anchorMax = new Vector2(0,0.5f); mlr.pivot = new Vector2(0,0.5f);
            mlr.anchoredPosition = new Vector2(CardPad + DishSize + 2f, -43f); mlr.sizeDelta = new Vector2(64f,22f);

            float ix = CardPad + DishSize + 16f;
            // 재료는 요리 아이콘 오른쪽으로 한 줄. 각 셀은 아이콘 위·수량 아래의 짧은 정보 단위다.
            for(int index=0; index<ids.Count; index++)
            {
                var id = ids[index];
                var ic = NewImage("Ing"+id, dr, IngSprite(id), Color.white);
                ic.raycastTarget = true;
                int capId = id;
                OnPointer(ic.gameObject, EventTriggerType.PointerEnter, _=>ShowTip(IngName(capId), ic.rectTransform));
                OnPointer(ic.gameObject, EventTriggerType.PointerExit, _=>HideTip());
                OnPointer(ic.gameObject, EventTriggerType.PointerClick, _=>ToggleTrack(capRid));
                ForwardScroll(ic.gameObject);
                var irt = ic.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0,0.5f); irt.pivot = new Vector2(0.5f,0.5f);
                float cellX = ix + index*IngredientCellW + IngredientCellW*0.5f;
                irt.anchoredPosition = new Vector2(cellX, 14f); irt.sizeDelta = new Vector2(IngSize, IngSize);
                var qty = NewText("Quantity", dr, hudFont, Ink, 13, TextAnchor.MiddleLeft);
                qty.rectTransform.anchorMin = qty.rectTransform.anchorMax = new Vector2(0,0.5f);
                qty.rectTransform.pivot = new Vector2(0.5f,0.5f);
                qty.rectTransform.anchoredPosition = new Vector2(cellX, -31f);
                qty.rectTransform.sizeDelta = new Vector2(IngredientCellW-8f, 22f);
                qty.alignment = TextAnchor.MiddleCenter;
                qty.resizeTextForBestFit = true;
                qty.resizeTextMinSize = 10; qty.resizeTextMaxSize = 16;
                var ingredient = IngRow(id);
                qty.text = PackQuantity(r.GramsPerTray[id], ingredient!=null ? ingredient.PackGrams : 0);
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
        // 과제3: 단계 설명 단어는 하드코딩 금지 — UITextTable(BoxBar.Step.*)에서 조회.
        internal static string StepName(SeolgiCooking.Step s) => T("BoxBar.Step."+s);

        // 과제3: 조리 "기구" 아이콘 — 기존 FurnitureIcons 재사용(StepType↔가구 매칭). 없는 단계는 null(플레이스홀더로 대체).
        internal static string StepIconPath(SeolgiCooking.Step s) => s switch
        {
            SeolgiCooking.Step.MixFlour => "FurnitureIcons/MixingBasin",
            SeolgiCooking.Step.FillSteamer => "FurnitureIcons/Steamer",
            SeolgiCooking.Step.Slice => "FurnitureIcons/CuttingBoard",
            SeolgiCooking.Step.GrindMugwort => "FurnitureIcons/Mill",
            SeolgiCooking.Step.BlendStrawberries => "FurnitureIcons/Juicer",
            SeolgiCooking.Step.RemoveStems => "FurnitureIcons/BerryPrep",
            SeolgiCooking.Step.Bake or SeolgiCooking.Step.TopPizza => "FurnitureIcons/PizzaOven",
            // 추가: 영문 조리 단계와 현재 작업대 아이콘을 연결한다.
            SeolgiCooking.Step.MakeRedBeanPaste => "FurnitureIcons/GasStove",
            SeolgiCooking.Step.ShapeRiceCake or SeolgiCooking.Step.AssembleCake => "FurnitureIcons/CuttingBoard",
            SeolgiCooking.Step.MixWrapperDough or SeolgiCooking.Step.KneadAndFlattenWrapper or
                SeolgiCooking.Step.MixBerryCream => "FurnitureIcons/BerryPrep",
            SeolgiCooking.Step.BakeWrapper => "FurnitureIcons/PizzaOven",
            _ => null // StackSugar 등 전용 아이콘 없음 — 플레이스홀더 단색 Image로 대체(새 아이콘 생성 금지)
        };

        // 과제3: 모노톤 HUD 톤(배경/텍스트) — 현재 진행 중인 단계만 밝게, 나머지는 흐리게.
        const float StepChipW=74f, StepChipH=64f, StepIconSize=30f;
        static readonly Color StepBgActive = new Color(0.09f,0.09f,0.10f,0.94f);
        static readonly Color StepBgDim    = new Color(0.04f,0.04f,0.05f,0.74f);
        static readonly Color StepTextActive = new Color(0.96f,0.96f,0.97f,1f);
        static readonly Color StepTextDim    = new Color(0.62f,0.62f,0.65f,1f);
        static readonly Color StepPlaceholderActive = new Color(0.78f,0.60f,0.24f,1f);
        static readonly Color StepPlaceholderDim    = new Color(0.42f,0.42f,0.44f,1f);

        // 추적 요리의 조리 단계를 하단 중앙에 아이콘+번호+설명으로 깔아 둔다(처음엔 숨김 → 순차 표시, 현재 단계만 강조).
        void BuildStepStrip(RiceCakeTable.Row row)
        {
            if(!stepStrip) return;
            int currentIndex = -1;
            if(row!=null && row.Steps!=null && counter && counter.kitchen && counter.kitchen.Current!=null && counter.kitchen.Current.ID==row.ID)
            {
                var cur = counter.kitchen.CurrentStep;
                for(int i=0;i<row.Steps.Length;i++) if(row.Steps[i]==cur){ currentIndex=i; break; }
            }
            if(row==lastStepRecipe && currentIndex==lastStepIndex) return; // 추적 대상/현재 단계 변화 없으면 재구성 생략
            lastStepRecipe = row;
            lastStepIndex = currentIndex;
            for(int i=stepStrip.childCount-1;i>=0;i--)
            {
                var old=stepStrip.GetChild(i).gameObject;
                old.SetActive(false);
                if(Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }
            stepsShown = 0; nextStep = 0f;
            if(row==null || row.Steps==null || row.Steps.Length==0){ stepStrip.gameObject.SetActive(true); return; }
            stepStrip.gameObject.SetActive(true);
            var rounded = RoundedSprite();
            float x = 0f;
            for(int i=0;i<row.Steps.Length;i++)
            {
                var step = row.Steps[i];
                bool active = i==currentIndex;
                var chip = NewPanel("Step"+i, stepStrip, rounded, active?StepBgActive:StepBgDim);
                var crt = chip.rectTransform;
                crt.anchorMin = crt.anchorMax = new Vector2(0,0); crt.pivot = new Vector2(0,0);
                crt.anchoredPosition = new Vector2(x, 0f); crt.sizeDelta = new Vector2(StepChipW, StepChipH);

                var iconPath = StepIconPath(step);
                var iconSprite = iconPath!=null ? LoadIcon(iconPath) : null;
                var iconColor = iconSprite!=null ? (active?StepTextActive:StepTextDim) : (active?StepPlaceholderActive:StepPlaceholderDim);
                var icon = NewImage("Icon", crt, iconSprite, iconColor);
                var irt = icon.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f,1f); irt.pivot = new Vector2(0.5f,1f);
                irt.anchoredPosition = new Vector2(0f,-7f); irt.sizeDelta = new Vector2(StepIconSize,StepIconSize);

                var numBadge = NewText("Num", crt, hudFont, active?StepTextActive:StepTextDim, 14, TextAnchor.UpperLeft);
                numBadge.text = (i+1).ToString();
                numBadge.fontStyle = FontStyle.Bold;
                var nrt = numBadge.rectTransform; nrt.anchorMin = nrt.anchorMax = new Vector2(0,1); nrt.pivot = new Vector2(0,1);
                nrt.anchoredPosition = new Vector2(6f,-4f); nrt.sizeDelta = new Vector2(20f,18f);

                var label = NewText("T", crt, hudFont, active?StepTextActive:StepTextDim, 13, TextAnchor.MiddleCenter);
                label.text = StepName(step);
                var trt = label.rectTransform; trt.anchorMin = new Vector2(0,0); trt.anchorMax = new Vector2(1,0);
                trt.pivot = new Vector2(0.5f,0); trt.anchoredPosition = new Vector2(0,3f); trt.sizeDelta = new Vector2(0,22f);

                x += StepChipW + 8f;
                chip.gameObject.SetActive(true); // 씬의 단계 HUD는 항상 표시한다
            }
            stepStrip.sizeDelta = new Vector2(Mathf.Max(0f,x-8f), StepChipH);

            if(!nextStepHint)
            {
                var hint = NewPanel("NextStepHint", (RectTransform)canvas.transform, rounded,
                    new Color(0.10f,0.10f,0.11f,0.96f));
                nextStepHint = hint.gameObject;
                var hrt = hint.rectTransform;
                // 설명/확정 버튼은 레시피 카드가 있는 좌상단이 아니라
                // 인벤토리 바로 위의 하단 중앙 고정 영역에 둔다.
                hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f,0f); hrt.pivot = new Vector2(0.5f,0f);
                hrt.anchoredPosition = new Vector2(0f,104f); hrt.sizeDelta = new Vector2(220f,32f);
                var space = NewPanel("ConfirmKey", hrt, rounded, new Color(0.86f,0.87f,0.89f,1f));
                var srt = space.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2(0f,0.5f); srt.pivot = new Vector2(0f,0.5f);
                srt.anchoredPosition = new Vector2(8f,0f); srt.sizeDelta = new Vector2(48f,22f);
                var sk = NewText("Key", srt, hudFont, new Color(0.08f,0.08f,0.09f,1f), 11, TextAnchor.MiddleCenter);
                sk.text = "Space"; sk.rectTransform.anchorMin=Vector2.zero; sk.rectTransform.anchorMax=Vector2.one;
                sk.rectTransform.offsetMin=Vector2.zero; sk.rectTransform.offsetMax=Vector2.zero;
                nextStepKey = sk;
                var nextText = NewText("Label", hrt, hudFont, Color.white, 13, TextAnchor.MiddleLeft);
                nextText.text = "다음 단계";
                var ntr = nextText.rectTransform;
                ntr.anchorMin = ntr.anchorMax = new Vector2(0f,0.5f); ntr.pivot = new Vector2(0f,0.5f);
                ntr.anchoredPosition = new Vector2(64f,0f); ntr.sizeDelta = new Vector2(96f,24f);
                nextStepLabel = nextText;
                OnPointer(hint.gameObject, EventTriggerType.PointerClick, _ =>
                {
                    var cabinet = counter && counter.kitchen && counter.kitchen.cooking
                        ? counter.kitchen.cooking.Cabinet : null;
                    cabinet?.ConfirmSelectionFromHud();
                });
                RegisterPressEffect(hint.gameObject, hint.gameObject.GetComponent<EventTrigger>());
            }
            nextStepHint.SetActive(false);
        }
    }
}
