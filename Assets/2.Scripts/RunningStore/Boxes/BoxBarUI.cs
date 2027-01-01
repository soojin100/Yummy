using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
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
        // Text와 TMP_Text가 섞인 프리팹도 같은 이름 키로 갱신한다.
        readonly Dictionary<string,TMP_Text> tmpLabels=new Dictionary<string,TMP_Text>();
        readonly Dictionary<string,GameObject> controls=new Dictionary<string,GameObject>();
        readonly HashSet<string> visible=new HashSet<string>();
        readonly HashSet<string> missing=new HashSet<string>();
        string clicked;
        string hoveredKey;
        internal string HoveredKey=>hoveredKey;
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
        Text currencyLabel;
        TMP_Text currencyTmpLabel;
        TMP_Text reputationTmp;
        Text currencyRuntime;
        RectTransform currencyChip, coinRt;
        string lastCurrency="";
        RectTransform dishRow, dishContent;
        ScrollRect dishScroll;
        RectTransform focusStack;
        Image[] slotIcons;
        Image[] slotBackgrounds;
        Color[] slotBaseColors;
        GameObject[] inventorySlots;
        Text[] slotKeyLabels;
        Outline[] slotOutlines;
        readonly List<GameObject> focusActionCards = new List<GameObject>();
        string dishSig="";
        float nextDish;
        int trackedId;                       // 추적 중인 요리(클릭) — 0이면 없음
        RectTransform stepStrip;             // 추적 요리의 조리 단계 띠
        GameObject nextStepHint;             // 요리모드 재료 선택 확정 버튼
        Text nextStepKey;
        Text nextStepLabel;
        GameObject ingredientSelectionPanel; // 실제 재료 선택 중에만 보이는 기존 패널
        GameObject tipGo; RectTransform tipRt; Text tip; TMP_Text tipTmp;  // 재료 이름 호버 툴팁
        GameObject keyHintGo; RectTransform keyHintRt; Image keyHintCap, keyHintMouse; Text keyHintLabel; TMP_Text keyHintTmp; // 상호작용 키 아이콘(대상 위치)
        Font hudFont;
        int stepsShown; float nextStep;      // 단계 순차 표시 상태
        bool initialized;
        RiceIngredientTable ingTable;
        RiceCakeTable riceTable;
        // DESIGN.md spacing/icon tokens; card height is two --space-16 units.
        // 주문 행: 좌측 요리 아이콘, 우측 재료 아이콘을 가로로 읽고 주문은 세로로 쌓는다.
        const float CardH=104f, CardPad=10f, DishSize=72f, IngSize=56f, IngGap=4f, CardGap=8f;
        const float QuantityWidth=76f;
        RiceCakeTable.Row lastStepRecipe;
        int lastStepIndex=-2; // 과제3: 직전에 강조 표시한 단계 인덱스(-1=없음, -2=미초기화)
        FiveBoxInventory bag;
        BoxInput input;
        TakeoutCounter counter;
        PriceTablet tablet;
        ShopLayout layout;
        bool tabletWasOpen;
        RectTransform tabletRoot;
        Vector3 tabletBaseScale = Vector3.one;
        bool tabletScaleCaptured;

        void PositionFocusNameCard(RectTransform card)
        {
            if(!card || !input || !input.HasFocusPoint)
            {
                if(card) card.gameObject.SetActive(false);
                return;
            }
            // 이름 카드는 FocusStack의 첫 번째 카드다. 부모가 이미 화면 하단
            // 고정 레이아웃을 소유하므로, 여기서 부모 좌표계의 (0,306)을
            // 다시 쓰면 카드가 스택 밖으로 밀려 사라진다. 위치는 프리팹의
            // VerticalLayoutGroup에만 맡긴다.
        }
        void Start()
        {
            if(initialized) return;
            bag=GetComponent<FiveBoxInventory>();
            input=GetComponent<BoxInput>();
            if(!bag || !input)
            {
                Debug.LogError("[BoxBarUI] 플레이어의 FiveBoxInventory 또는 BoxInput 연결이 없습니다.",this);
                enabled=false;
                return;
            }
            if(!counter) counter=FindFirstObjectByType<TakeoutCounter>();
            if(!canvas) canvas=FindStoreCanvas();
            // 씬 로드 순서에 따라 한 번 늦게 생성될 수 있으므로 영구 비활성화하지
            // 않는다. LateUpdate가 다음 프레임에 같은 초기화를 재시도한다.
            if(!canvas || !counter) return;
            // 씬 직렬화 값이 비어 있어도 Play 화면에서 HUD 문자가 사라지지 않게 한다.
            // TakeoutCounter의 Awake 순서에 의존하지 않고 BoxBarUI가 한글 가능 폰트를 직접 확보한다.
            hudFont = font ? font : (counter.font ? counter.font : FindAuthoredHudFont());
            if(!hudFont)
                hudFont = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},16);
            if(!hudFont)
                hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tablet=counter.GetComponent<PriceTablet>();
            layout=counter.GetComponent<ShopLayout>();
            if(!tablet) tablet=FindFirstObjectByType<PriceTablet>();
            if(!layout) layout=FindFirstObjectByType<ShopLayout>();
            if(!tablet || !layout)
            {
                // 태블릿/배치 시스템은 보조 UI다. 둘 중 하나가 늦게 뜨거나
                // 해당 씬에 없다고 HUD 전체를 꺼 버리면 모든 텍스트가 함께 사라진다.
                // HUD 바인딩은 계속하고, 실제 사용 지점에서만 null-safe 처리한다.
                Debug.LogWarning("[BoxBarUI] PriceTablet 또는 ShopLayout이 없어 보조 UI만 건너뜁니다.",counter);
            }
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
            {
                // 씬 안에는 여러 개의 Caption/Summary가 존재할 수 있다.
                // 마지막 항목으로 덮어쓰면 실행 순서와 프리팹 임포트 상태에 따라 HUD가 달라진다.
                // 이름 기반 바인딩은 최초의 authored 항목 하나만 고정하고 중복 항목은 건드리지 않는다.
                if(!panels.ContainsKey(t.name)) panels.Add(t.name,t.gameObject);
            }
            ConfigureAuthoredContainment();
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
            {
                if(IsUnderYummy(text.transform)) continue; // HUD 요소는 자동숨김/라벨 시스템에서 제외
                var key=text.name;
                // 같은 이름의 설명 텍스트를 여러 개 등록하면 마지막 프리팹이 앞의 UI를 바꾼다.
                if(labels.ContainsKey(key)) continue;
                if(!text.font || text.font.name=="LegacyRuntime" || text.font.name=="Arial")
                    text.font=hudFont;
                labels[key]=text;
                var button=text.transform.parent.GetComponent<Button>();
                controls[key]=button?button.gameObject:text.gameObject;
                if(button) RegisterInteraction(button.gameObject,key);
            }
            foreach(var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                if(!text || IsUnderYummy(text.transform)) continue;
                var key=text.name;
                if(tmpLabels.ContainsKey(key)) continue;
                EnsureTmpFont(text);
                tmpLabels[key]=text;
                var button=text.transform.parent ? text.transform.parent.GetComponent<Button>() : null;
                if(!controls.ContainsKey(key)) controls[key]=button?button.gameObject:text.gameObject;
                if(button && !labels.ContainsKey(key)) RegisterInteraction(button.gameObject,key);
            }
            // Reputation은 StoreUI의 authored 별점 하나를 게임 로직과 직접 연결한다.
            // 공통 HUD 텍스트 제외 규칙에 걸려도 새 오브젝트를 만들지 않고 기존 자식만 사용한다.
            if(panels.TryGetValue("Reputation",out var reputationGo) && reputationGo)
            {
                var reputationText=reputationGo.GetComponent<Text>();
                if(reputationText) labels["Reputation"]=reputationText;
            }
            if(panels.TryGetValue("Yummy Grid Eye",out var eye))
            {
                var eyeButton=eye.GetComponent<Button>();
                if(eyeButton && layout) RegisterInteraction(eyeButton.gameObject,null,()=>layout.ToggleGrid(input));
            }
            // Inventory.prefab가 슬롯과 SlotIcon0~4를 소유한다. 런타임에서
            // 슬롯을 만들거나 배치하지 않는다. 누락이면 조용히 다른 UI를
            // 생성하지 말고 프리팹 연결 오류로 드러내야 Play 전후가 같아진다.
            if(!BindSlotIcons())
                Debug.LogError("[BoxBarUI] Inventory.prefab의 SlotIcon0~4를 찾지 못했습니다. 런타임 슬롯 생성은 금지됩니다.");
            if(panels.ContainsKey("Yummy Currency") && panels.ContainsKey("Yummy Dishes")) BindTopHud();
            else Debug.LogError("[BoxBarUI] authored HUD(Yummy Currency/Yummy Dishes)가 없습니다. 런타임 HUD 생성은 금지됩니다.");
        }

        Canvas FindStoreCanvas()
        {
            Canvas fallback=null;
            Canvas riceShopRoot=null;
            foreach(var candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if(!candidate) continue;
                // RiceShopCanvas is the actual Canvas. StoreUI is a RectTransform
                // child prefab, not a Canvas, so looking for a Canvas named StoreUI
                // leaves the entire authored text hierarchy unbound.
                if(candidate.name=="RiceShopCanvas") riceShopRoot=candidate;
                if(candidate.transform.parent && candidate.transform.parent.name=="RiceShopCanvas")
                    fallback=candidate;
            }
            if(riceShopRoot) return riceShopRoot;
            if(fallback) return fallback;
            foreach(var candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if(!candidate) continue;
                foreach(var child in candidate.GetComponentsInChildren<Transform>(true))
                    if(child.name=="StoreUI") return candidate;
            }
            return null;
        }

        void ConfigureAuthoredContainment()
        {
            // Keep the restored Tablet and authored explanation panels bound to
            // the components already authored in the prefab. Do not add masks,
            // EventTriggers, or replacement objects at runtime: that made the
            // editor hierarchy differ from the Play hierarchy and hid prefab
            // regressions.
            string[] bounded = {
                "Tablet", "PadHome", "PadRecipePage", "PadCartPage", "PadSalesPage",
                "PadStockPage", "PadMailPage", "FocusStack", "FocusNameCard",
                "FocusActionCard0", "FocusActionCard1", "FocusActionCard2",
                "Yummy Tip", "Yummy Dishes", "NextStepHint"
            };
            foreach(var name in bounded)
            {
                if(!panels.TryGetValue(name, out var go) || !go) continue;
                var rect = go.GetComponent<RectTransform>();
                if(name == "Tablet" && rect)
                {
                    tabletRoot = rect;
                    if(!tabletScaleCaptured)
                    {
                        tabletBaseScale = rect.localScale;
                        tabletScaleCaptured = true;
                    }
                }
                foreach(var text in go.GetComponentsInChildren<Text>(true))
                {
                    text.horizontalOverflow = HorizontalWrapMode.Wrap;
                    text.verticalOverflow = VerticalWrapMode.Truncate;
                    text.resizeTextForBestFit = false;
                }
                foreach(var text in go.GetComponentsInChildren<TMP_Text>(true))
                {
                    text.textWrappingMode = TextWrappingModes.Normal;
                    text.overflowMode = TextOverflowModes.Ellipsis;
                    text.enableAutoSizing = false;
                }
            }

            if(canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay && !canvas.worldCamera)
                canvas.worldCamera = input && input.view ? input.view : Camera.main;
        }

        void FitTabletToAvailableArea()
        {
            if(!tabletRoot || !tabletRoot.parent) return;
            var parent = tabletRoot.parent as RectTransform;
            if(!parent) return;
            var contentSize = tabletRoot.rect.size;
            var available = parent.rect.size - new Vector2(48f,48f);
            if(contentSize.x <= 0f || contentSize.y <= 0f || available.x <= 0f || available.y <= 0f) return;
            var factor = Mathf.Min(1f, available.x / contentSize.x, available.y / contentSize.y);
            tabletRoot.localScale = tabletBaseScale * factor;
        }

        void MaintainTabletFocus(bool open)
        {
            var events = EventSystem.current;
            if(!events) return;
            var tabletRoot = panels.TryGetValue("Tablet", out var tabletGo) ? tabletGo : null;
            if(!open)
            {
                var selected = events.currentSelectedGameObject;
                if(selected && tabletRoot && selected.transform.IsChildOf(tabletRoot.transform))
                    events.SetSelectedGameObject(null);
                return;
            }

            // Select only on the closed -> open edge, or when the selected control was
            // lost. This keeps mouse hover and user navigation intact after opening.
            var current = events.currentSelectedGameObject;
            if(tabletWasOpen && current && current.activeInHierarchy) return;
            if(!tabletRoot) return;
            var selectables = tabletRoot.GetComponentsInChildren<Selectable>(true);
            Selectable first = null;
            foreach(var selectable in selectables)
            {
                if(!selectable || !selectable.isActiveAndEnabled || !selectable.interactable) continue;
                if(selectable.gameObject.name == "Close") { first = selectable; break; }
                if(first == null) first = selectable;
            }
            if(first) events.SetSelectedGameObject(first.gameObject);
        }

        Font FindAuthoredHudFont()
        {
            if(!canvas) return null;
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
                if(text && text.font && text.font.name!="Arial") return text.font;
            return null;
        }

        static bool HasAnyText(RectTransform root)
        {
            return root && (root.GetComponentsInChildren<Text>(true).Length>0 ||
                            root.GetComponentsInChildren<TMP_Text>(true).Length>0);
        }

        static TMP_FontAsset FindAuthoredTmpFont()
        {
            foreach(var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(text && text.font) return text.font;
            return Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
        }

        static void EnsureTmpFont(TMP_Text text)
        {
            if(!text) return;
            if(!text.font) text.font=FindAuthoredTmpFont();
            text.enabled=true;
        }

        // 인벤토리 각 칸의 왼쪽 아래에 1~5 키캡을 고정한다. 기존 숫자 Text는 재사용하고
        // 배경 Image만 보강하므로 슬롯/아이템 바인딩과 사용자의 프리팹 수정을 건드리지 않는다.
        void StyleInventoryKeycaps()
        {
            // 인벤토리 슬롯의 위치·크기·키캡 배경·텍스트 스타일은
            // InventorySlot.prefab이 단일 소스다. Play 진입 시 값을 덮어쓰지 않는다.
        }

        // Button.onClick 대신 EventTrigger로 클릭/호버를 등록한다(과제A: 중복등록 방지 위해 전면 치환).
        // key가 있으면 clicked=key(+hoveredKey 추적)로 기존 Button()/AuthoredButton() 판정과 호환.
        // onClickOverride가 주어지면 key 판정 대신 그 콜백을 직접 호출(Yummy Grid Eye 등 1회성 버튼용).
        void RegisterInteraction(GameObject go,string key,System.Action onClickOverride=null)
        {
            if(!go) return;
            // Authored uGUI Buttons already own the correct submit/click path.
            // Reuse it instead of adding an EventTrigger component to every button
            // at runtime, which otherwise makes the hierarchy differ in Play Mode.
            var authoredButton=go.GetComponent<Button>();
            if(authoredButton)
            {
                if(onClickOverride!=null) authoredButton.onClick.AddListener(()=>onClickOverride());
                else if(key!=null) authoredButton.onClick.AddListener(()=>clicked=key);
                return;
            }
            var trigger=go.GetComponent<EventTrigger>();
            // Non-Button authored controls must already own their EventTrigger.
            // Never add interaction components during Play Mode: doing so makes
            // the hierarchy/component list differ after debugging.
            if(!trigger) return;
            var clickEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerClick};
            if(onClickOverride!=null) clickEntry.callback.AddListener(_=>onClickOverride());
            else clickEntry.callback.AddListener(_=>clicked=key);
            trigger.triggers.Add(clickEntry);
            if(key!=null)
            {
                var enterEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerEnter};
                enterEntry.callback.AddListener(_=>hoveredKey=key);
                trigger.triggers.Add(enterEntry);
                var exitEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerExit};
                exitEntry.callback.AddListener(_=>{ if(hoveredKey==key) hoveredKey=null; });
                trigger.triggers.Add(exitEntry);
            }
            // 과제2: 버튼 눌렀다/뗐을 때 시각 피드백(스케일 축소+배경 어둡게). 텍스트가 자식이면
            // go(배경 Image) 스케일에 같이 따라 움직이므로 별도 처리 불필요. 전부 EventTrigger 기반.
            RegisterPressEffect(go,trigger);
        }

        // go의 RectTransform을 PointerDown에 살짝 축소+배경 어둡게, PointerUp/PointerExit에 원복.
        void RegisterPressEffect(GameObject go,EventTrigger trigger)
        {
            var rt=go.GetComponent<RectTransform>();
            if(!rt) return;
            var originalScale=rt.localScale;
            var pressedScale=originalScale*0.95f;
            var img=go.GetComponent<Image>();
            Color? originalColor=img?img.color:(Color?)null;
            Color Darken(Color c)=>new Color(c.r*0.82f,c.g*0.82f,c.b*0.82f,c.a);
            void Press()
            {
                rt.localScale=pressedScale;
                if(img && originalColor.HasValue) img.color=Darken(originalColor.Value);
            }
            void Release()
            {
                rt.localScale=originalScale;
                if(img && originalColor.HasValue) img.color=originalColor.Value;
            }
            var downEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerDown};
            downEntry.callback.AddListener(_=>Press());
            trigger.triggers.Add(downEntry);
            var upEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerUp};
            upEntry.callback.AddListener(_=>Release());
            trigger.triggers.Add(upEntry);
            var pressExitEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerExit};
            pressExitEntry.callback.AddListener(_=>Release());
            trigger.triggers.Add(pressExitEntry);
        }

        // 동명 오브젝트 충돌 경고용 계층 경로 문자열.
        static string GetPathOf(Transform t)
        {
            var path=t.name;
            for(var p=t.parent; p!=null; p=p.parent)
                path=p.name+"/"+path;
            return path;
        }

        // "Yummy …" 루트 아래 요소인지(편집모드에 authored된 HUD) — 자동숨김 대상에서 빼기 위함.
        static bool IsUnderYummy(Transform t)
        {
            for(var p=t; p!=null; p=p.parent)
                if(p.name.StartsWith("Yummy ")) return true;
            return false;
        }

        // Inventory.prefab의 공유 InventorySlot.prefab 인스턴스 내부만 바인딩한다.
        // SlotIcon0~4를 캔버스 전체에서 이름으로 찾으면 복제 슬롯과 충돌하므로
        // 각 Slot 인스턴스의 자식에서 아이콘·키·선택 외곽선을 함께 수집한다.
        bool BindSlotIcons()
        {
            Transform inventory=null;
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
                if(t.name=="Inventory") { inventory=t; break; }
            if(!inventory) return false;

            var slots=new List<Transform>();
            foreach(Transform child in inventory)
                if(child.name.StartsWith("Slot ",System.StringComparison.Ordinal)) slots.Add(child);
            slots.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
            if(slots.Count!=FiveBoxInventory.Capacity) return false;

            var icons=new Image[FiveBoxInventory.Capacity];
            var backgrounds=new Image[FiveBoxInventory.Capacity];
            var baseColors=new Color[FiveBoxInventory.Capacity];
            var keys=new Text[FiveBoxInventory.Capacity];
            var outlines=new Outline[FiveBoxInventory.Capacity];
            var slotObjects=new GameObject[FiveBoxInventory.Capacity];
            for(int i=0;i<slots.Count;i++)
            {
                var icon=FindChildWithPrefix(slots[i],"SlotIcon")?.GetComponent<Image>();
                var key=FindChildWithPrefix(slots[i],"KeyNumber")?.GetComponent<Text>();
                if(!icon || !key) return false;
                var background=slots[i].GetComponent<Image>();
                // Selection highlighting is optional, but it must be authored
                // on the inventory prefab. Do not add an Outline component at
                // runtime because that changes the hierarchy after Play.
                var outline=slots[i].GetComponent<Outline>();
                if(outline)
                {
                    outline.effectColor=new Color(0.96f,0.78f,0.28f,0.95f);
                    outline.effectDistance=new Vector2(2.5f,-2.5f);
                    outline.useGraphicAlpha=true;
                    outline.enabled=false;
                }
                icons[i]=icon; backgrounds[i]=background; baseColors[i]=background ? background.color : Color.white;
                keys[i]=key; outlines[i]=outline; slotObjects[i]=slots[i].gameObject;
            }
            slotIcons=icons; slotBackgrounds=backgrounds; slotBaseColors=baseColors;
            slotKeyLabels=keys; slotOutlines=outlines; inventorySlots=slotObjects;
            return true;
        }

        static Transform FindChildWithPrefix(Transform root,string prefix)
        {
            foreach(Transform child in root)
                if(child.name.StartsWith(prefix,System.StringComparison.Ordinal)) return child;
            return null;
        }

        // 편집모드에 authored된 상단 HUD(칩·주문 컨테이너·단계·툴팁)를 참조로 집는다(런타임 생성과 동일 결과).
        void BindTopHud()
        {
            hudFont = font ? font : (counter.font ? counter.font : hudFont);
            if(labels.TryGetValue("Status", out var st) && st)
            {
                st.gameObject.SetActive(false);
                var pimg = st.transform.parent ? st.transform.parent.GetComponent<Image>() : null;
                if(pimg) pimg.enabled=false;
            }
            if(panels.TryGetValue("Yummy Currency", out var chip) && chip) currencyChip = chip.GetComponent<RectTransform>();
            if(panels.TryGetValue("Coin", out var coin) && coin) coinRt = coin.GetComponent<RectTransform>();
            if(panels.TryGetValue("Currency", out var cur) && cur) currencyLabel = cur.GetComponent<Text>();
            if(panels.TryGetValue("Currency", out cur) && cur) currencyTmpLabel = cur.GetComponent<TMP_Text>();
            // 중첩 프리팹/구형 Canvas가 같은 이름을 가진 경우에도 실제 통화 칩을 선택한다.
            if(!currencyChip || !HasAnyText(currencyChip))
            {
                foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    if(t.name!="Yummy Currency") continue;
                    var candidate=t.GetComponent<RectTransform>();
                    if(candidate && HasAnyText(candidate))
                    { currencyChip=candidate; break; }
                }
            }
            if(currencyChip && !currencyLabel)
                currencyLabel=currencyChip.GetComponentInChildren<Text>(true);
            if(currencyChip && !currencyTmpLabel)
                currencyTmpLabel=currencyChip.GetComponentInChildren<TMP_Text>(true);
            if(panels.TryGetValue("Yummy Dishes", out var dr) && dr) dishRow = dr.GetComponent<RectTransform>();
            if(panels.TryGetValue("Yummy Steps", out var ss) && ss)
            {
                stepStrip = ss.GetComponent<RectTransform>();
                // 레시피 카드 바로 아래의 좌상단 고정 영역. 카메라/조준점과 무관하다.
                stepStrip.anchorMin = stepStrip.anchorMax = new Vector2(0f,1f);
                stepStrip.pivot = new Vector2(0f,1f);
                // 주문 카드(104px) 아래에 20px 이상의 여백을 둔다.
                // 진입 프레임에 단계 카드가 주문 카드와 겹치지 않도록 고정한다.
                stepStrip.anchoredPosition = new Vector2(24f,-150f);
                stepStrip.gameObject.SetActive(true);
            }
            if(panels.TryGetValue("Ingredient Selection", out var selection) && selection)
                ingredientSelectionPanel = selection;
            HideLegacyInstructionPanels();
            if(panels.TryGetValue("Yummy Tip", out var tp) && tp)
            {
                tipGo = tp; tipRt = tp.GetComponent<RectTransform>();
                if(panels.TryGetValue("TipText", out var tt) && tt) tip = tt.GetComponent<Text>();
                if(panels.TryGetValue("TipText", out tt) && tt) tipTmp = tt.GetComponent<TMP_Text>();
                tipGo.SetActive(false);
            }
            // authored HUD 텍스트는 Start 폰트보정에서 제외되므로 bind 시 런타임 폰트를 강제 지정(빈 폰트→안 보임 방지).
            if(currencyLabel)
            {
                if(!currencyLabel.font) currencyLabel.font = hudFont;
            }
            EnsureTmpFont(currencyTmpLabel);
            SetCurrencyDisplay(counter.Balance.ToString("N0"));
            if(tip && !tip.font) tip.font = hudFont;
            EnsureTmpFont(tipTmp);
            // Authored HUD is the single visual source of truth. Do not restyle,
            // resize, reposition, or hide scene/prefab elements when entering
            // Play; that made the debug screen differ from the edited screen.
            // Focus cards are the only runtime-owned elements because their
            // count depends on the currently focused interaction.
            StyleAuthoredHudPanels();
            StyleInventoryKeycaps();
            BuildFocusCards();
            if(panels.TryGetValue("Yummy KeyHint", out var kh) && kh)
            {
                keyHintGo = kh; keyHintRt = kh.GetComponent<RectTransform>();
                if(panels.TryGetValue("KeyCap", out var cap) && cap) keyHintCap = cap.GetComponent<Image>();
                if(panels.TryGetValue("KeyCapText", out var ck) && ck)
                {
                    keyHintLabel = ck.GetComponent<Text>();
                    keyHintTmp = ck.GetComponent<TMP_Text>();
                    if(keyHintLabel){ keyHintLabel.font = hudFont; keyHintLabel.color = Color.white; }
                    EnsureTmpFont(keyHintTmp);
                }
                if(panels.TryGetValue("KeyMouse", out var mo) && mo) keyHintMouse = mo.GetComponent<Image>();
                keyHintGo.SetActive(false);
            }
            dishSig = "\uFFFF"; // 강제 1회 재구성
            RefreshDishCards();
            initialized=true;
        }

        // 발표 HUD에서 폐기된 상단 설명 패널이 다시 살아나지 않도록 한다.
        // 재료 선택 패널 자체는 삭제하지 않고, 실제 선택 중에만 LateUpdate에서 켠다.
        void HideLegacyInstructionPanels()
        {
            foreach(var t in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                if(!t) continue;
                string value=t.text ?? string.Empty;
                if(value.Contains("클릭해 담으세요") || value.Contains("ESC 취소") || value.Contains("V 메뉴 변경"))
                {
                    var root=t.transform;
                    while(root.parent && root.parent != canvas.transform && root.parent.name != "Ingredient Selection")
                        root=root.parent;
                    if(root.name != "Yummy Dishes" && root.name != "Yummy Steps")
                        root.gameObject.SetActive(false);
                }
            }
        }

        // 씬에 이미 있는 상호작용 안내와 평판을 둥근 반투명 칩으로 정리한다.
        // 오브젝트를 삭제·재생성하지 않고 Image/RectTransform 속성만 보강한다.
        void StyleAuthoredHudPanels()
        {
            foreach(var key in new[]{"Yummy Currency","MouseHintBackdrop","FocusBackdrop","FocusNameCard"})
            {
                if(!panels.TryGetValue(key,out var go) || !go) continue;
                var image = go.GetComponent<Image>();
                if(!image) continue;
                image.sprite = RoundedSprite();
                image.type = Image.Type.Sliced;
                image.raycastTarget = false;
            }
            for(int i=1;i<=FiveBoxInventory.Capacity;i++)
            {
                if(!panels.TryGetValue("Slot "+i,out var slot) || !slot) continue;
                var image=slot.GetComponent<Image>();
                if(!image) continue;
                image.raycastTarget=false;
            }
            if(panels.TryGetValue("MouseHintText",out var mouse) && mouse)
            {
                // 설명은 조준 대상별 카드로만 표시한다. 우측 고정 마우스 패널은 사용하지 않는다.
                mouse.SetActive(false);
                if(panels.TryGetValue("MouseHintBackdrop",out var mouseBg) && mouseBg)
                    mouseBg.SetActive(false);
            }
            if(panels.TryGetValue("MouseHintBackdrop",out var hiddenMouseBg) && hiddenMouseBg)
                hiddenMouseBg.SetActive(false);
            if(!panels.TryGetValue("Reputation",out var reputation) || !reputation) return;
            var repText = reputation.GetComponent<Text>();
            reputationTmp = reputation.GetComponent<TMP_Text>();
            if(repText)
            {
                repText.font=hudFont; repText.color=new Color(0.96f,0.97f,0.98f,1f);
                repText.alignment=TextAnchor.MiddleCenter; repText.fontSize=22;
            }
            EnsureTmpFont(reputationTmp);
            if(reputationTmp)
            {
                reputationTmp.color=new Color(0.96f,0.97f,0.98f,1f);
                reputationTmp.alignment=TextAlignmentOptions.Center;
                reputationTmp.fontSize=22f;
                reputationTmp.gameObject.SetActive(true);
            }
            var parent = reputation.transform.parent as RectTransform;
            if(!parent) return;
            var back = parent.Find("ReputationBack");
            // 평점 배경은 씬에 authored된 단일 오브젝트만 사용한다.
            // Play 때 없는 오브젝트를 생성하면 편집 화면과 실행 화면이 달라지고 중복 HUD가 생긴다.
            if(back && back.TryGetComponent<Image>(out var existingBack))
            {
                existingBack.sprite = RoundedSprite();
                existingBack.type = Image.Type.Sliced;
                existingBack.rectTransform.sizeDelta=new Vector2(140f,48f);
            }
            if(repText)
            {
                reputation.SetActive(true);
                var rrt=repText.rectTransform;
                rrt.sizeDelta=new Vector2(140f,48f);
            }
            if(reputationTmp)
            {
                reputation.SetActive(true);
                reputationTmp.rectTransform.sizeDelta=new Vector2(140f,48f);
            }
            var reputationPanel = back ? back.GetComponent<RectTransform>() : reputation.GetComponent<RectTransform>();
            AlignReputationToCurrency(reputationPanel, repText ? repText.rectTransform :
                (reputationTmp ? reputationTmp.rectTransform : null));
        }

        // 평점은 화면 좌표를 하드코딩하지 않고 실제 재화 칩의 오른쪽 위 기준으로
        // 배치한다. 디버그 HUD나 해상도 변경으로 재화 칩 폭이 달라져도 두 칩이
        // 같은 행에서 일정한 간격을 유지하며, authored Reputation 패널만 이동한다.
        void AlignReputationToCurrency(RectTransform reputationPanel, RectTransform reputationText)
        {
            if(!reputationPanel || !currencyChip) return;
            if(reputationPanel.parent != currencyChip.parent) return;
            reputationPanel.anchorMin=reputationPanel.anchorMax=new Vector2(1f,1f);
            reputationPanel.pivot=new Vector2(1f,1f);
            reputationPanel.sizeDelta=new Vector2(140f,48f);
            reputationPanel.anchoredPosition=currencyChip.anchoredPosition+
                new Vector2(-currencyChip.rect.width-12f,0f);
            if(reputationText && reputationText.parent == reputationPanel.parent)
            {
                reputationText.anchorMin=reputationPanel.anchorMin;
                reputationText.anchorMax=reputationPanel.anchorMax;
                reputationText.pivot=reputationPanel.pivot;
                reputationText.sizeDelta=reputationPanel.sizeDelta;
                reputationText.anchoredPosition=reputationPanel.anchoredPosition;
            }
        }

        void AddMouseHintIcon(RectTransform parent,string name,bool right,Vector2 position)
        {
            var existing=parent.Find(name);
            Image image=existing?existing.GetComponent<Image>():null;
            if(!image) image=NewImage(name,parent,MouseSprite(right),Color.white);
            image.sprite=MouseSprite(right); image.preserveAspect=true; image.raycastTarget=false;
            var rt=image.rectTransform;
            rt.anchorMin=rt.anchorMax=new Vector2(0f,0.5f); rt.pivot=new Vector2(0.5f,0.5f);
            rt.anchoredPosition=position; rt.sizeDelta=new Vector2(22f,32f);
        }

        // 레퍼런스와 같은 대상 중심 UX: 조준 대상명과 행동 설명을 각각의 카드로
        // 분리해 중앙 하단에 쌓는다. 우측 MouseHint는 전역 마우스 보조 안내만 담당한다.
        void BuildFocusCards()
        {
            if(!canvas || !canvas.transform) return;
            var root=canvas.transform as RectTransform;
            if(!root) return;
            // FocusStack는 StoreUI 프리팹 안에 중첩되어 있으므로 Transform.Find
            // (직계 자식 전용)으로 찾으면 항상 실패해 런타임 중복이 생긴다.
            // Start에서 수집한 authored 계층의 단일 오브젝트를 먼저 재사용한다.
            RectTransform stack=null;
            if(panels.TryGetValue("FocusStack",out var authoredStack) && authoredStack)
                stack=authoredStack.GetComponent<RectTransform>();
            if(!stack) stack=root.Find("FocusStack") as RectTransform;
            if(!stack)
            {
                Debug.LogError("[BoxBarUI] 씬의 StoreUI/FocusStack 프리팹이 없습니다. 런타임 설명창을 생성하지 않습니다.", this);
                focusStack=null;
                focusActionCards.Clear();
                return;
            }
            focusStack=stack;
            // 설명창은 조준 대상마다 따라다니지 않는 고정 HUD다.
            // 기존 UX 기준인 화면 하단 중앙을 단일 위치로 유지한다.
            focusStack.anchorMin=focusStack.anchorMax=new Vector2(.5f,0f);
            focusStack.pivot=new Vector2(.5f,0f);
            // 인벤토리는 화면 최하단의 고정 영역이다. 액션 카드는 그 위에
            // 별도의 띠로 놓아 슬롯과 겹치지 않게 한다.
            focusStack.anchoredPosition=new Vector2(0f,112f);
            focusStack.sizeDelta=new Vector2(520f,184f);
            var focusLayout=focusStack.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            focusLayout.spacing=8f;
            focusLayout.childAlignment=TextAnchor.LowerCenter;
            focusLayout.childControlWidth=false;
            focusLayout.childControlHeight=false;
            focusLayout.childForceExpandWidth=false;
            focusLayout.childForceExpandHeight=false;
            Text nameCard=null;
            if(panels.TryGetValue("FocusNameCard",out var authoredNameCard) && authoredNameCard)
                nameCard=authoredNameCard.GetComponentInChildren<Text>(true);
            if(!nameCard)
            {
                Debug.LogError("[BoxBarUI] 씬의 FocusNameCard/FocusNameValue 프리팹이 없습니다. 런타임 설명창을 생성하지 않습니다.", this);
                focusStack.gameObject.SetActive(false);
                focusActionCards.Clear();
                return;
            }
            // panels에는 카드 배경을 저장한다. 텍스트 자식을 저장하면 LateUpdate의
            // FocusNameValue 탐색이 실패해 이름 카드가 영원히 비어 보인다.
            panels["FocusNameCard"]=nameCard.transform.parent ? nameCard.transform.parent.gameObject : nameCard.gameObject;
            focusActionCards.Clear();
              // Keep one authored card set alive for the whole scene. Content and
              // visibility change with the target; cards are never created in LateUpdate.
            for(int i=0;i<3;i++)
            {
                if(!panels.TryGetValue("FocusActionCard"+i,out var authoredAction) || !authoredAction)
                    continue;
                authoredAction.SetActive(false);
                focusActionCards.Add(authoredAction);
            }
            if(nameCard.transform.parent) nameCard.transform.parent.SetAsLastSibling();
        }

        static void ResizeFocusCard(Text value,GameObject card,bool withKey)
        {
            if(!value || !card) return;
            // 카드 폭은 authored 프리팹의 임의 고정값을 기준으로 하지 않고
            // 현재 표시 문자열의 실제 preferred width에서 계산한다.
            float textWidth=Mathf.Ceil(value.preferredWidth);
            float width=Mathf.Clamp(textWidth+(withKey?78f:28f),withKey?150f:120f,720f);
            var cardRt=card.GetComponent<RectTransform>();
            if(cardRt)
            {
                var size=cardRt.sizeDelta;
                size.x=width;
                cardRt.sizeDelta=size;
            }
            var element=card.GetComponent<UnityEngine.UI.LayoutElement>();
            if(element) element.preferredWidth=width;
            var textRt=value.rectTransform;
            if(withKey)
            {
                textRt.anchorMin=textRt.anchorMax=new Vector2(0f,.5f);
                textRt.pivot=new Vector2(0f,.5f);
                textRt.anchoredPosition=new Vector2(54f,0f);
                textRt.sizeDelta=new Vector2(Mathf.Max(40f,width-66f),42f);
            }
            else
            {
                textRt.anchorMin=Vector2.zero;
                textRt.anchorMax=Vector2.one;
                textRt.offsetMin=new Vector2(14f,0f);
                textRt.offsetMax=new Vector2(-14f,0f);
            }
        }

        static string ActionKey(string action)
        {
            if(string.IsNullOrWhiteSpace(action)) return "";
            var p=action.Trim().Split(new[]{' '},2,System.StringSplitOptions.RemoveEmptyEntries);
            return p.Length>1?p[0]:"";
        }
        static string ActionDescription(string action)
        {
            if(string.IsNullOrWhiteSpace(action)) return "";
            var p=action.Trim().Split(new[]{' '},2,System.StringSplitOptions.RemoveEmptyEntries);
            return p.Length>1?p[1].Trim():p[0];
        }

        internal void Label(string key,string value)
        {
            if(key=="Status"){ SetCurrencyDisplay(value); return; }
            labels.TryGetValue(key,out var label);
            tmpLabels.TryGetValue(key,out var tmpLabel);
            if(!label && !tmpLabel)
            {
                // 프리팹이 임포트될 때 초기 캐시보다 늦게 자식이 연결되는
                // 경우를 위해, 매 프레임 생성하지 않고 최초 1회만 재탐색한다.
                // 기존 authored Text/TMP만 사용하므로 중복 UI를 만들지 않는다.
                if(canvas)
                {
                    foreach(var candidate in canvas.GetComponentsInChildren<Text>(true))
                        if(candidate && candidate.name==key)
                        {
                            label=candidate;
                            labels[key]=label;
                            break;
                        }
                    if(!label)
                        foreach(var candidate in canvas.GetComponentsInChildren<TMP_Text>(true))
                            if(candidate && candidate.name==key)
                            {
                                tmpLabel=candidate;
                                EnsureTmpFont(tmpLabel);
                                tmpLabels[key]=tmpLabel;
                                break;
                            }
                }
                if(!label && !tmpLabel)
                {
                    if(missing.Add(key)) Debug.LogWarning($"Shop Canvas에서 {key} 텍스트 연결을 확인하세요.",canvas);
                    return;
                }
            }
            visible.Add(key);
            if(label)
            {
                label.text=value;
                label.enabled=true;
                if(!label.font) label.font=hudFont;
            }
            if(tmpLabel)
            {
                EnsureTmpFont(tmpLabel);
                tmpLabel.text=value;
            }
        }

        // 통화 칩 안의 authored Text/TMP가 어느 프리팹 계층에 있더라도 같은 값으로 맞춘다.
        // 특정 컴포넌트 하나만 잡으면 중첩 프리팹의 실제 표시 텍스트가 남는 문제가 생긴다.
        void SetCurrencyDisplay(string value)
        {
            if(string.IsNullOrEmpty(value)) value = "0";
            if(value.Contains("냥")) value = value.Replace("냥", "");
            lastCurrency=value;
            if(currencyLabel)
            {
                currencyLabel.text=value;
                currencyLabel.enabled=true;
                if(!currencyLabel.font) currencyLabel.font=hudFont;
            }
            if(currencyTmpLabel)
            {
                EnsureTmpFont(currencyTmpLabel);
                currencyTmpLabel.text=value;
            }
            if(currencyChip==null) return;
            // Currency는 씬에 있는 authored Text 하나만 갱신한다.
            // CurrencyRuntime을 생성하거나 기존 텍스트를 끄지 않아 편집/Play 결과를 동일하게 유지한다.
            if(currencyLabel)
            {
                currencyLabel.text=value;
                currencyLabel.enabled=true;
            }
            foreach(var t in currencyChip.GetComponentsInChildren<TMP_Text>(true))
            {
                if(!t.font)
                {
                    var fallback=Resources.Load<TMP_FontAsset>("Fonts & Materials/NanumGothic SDF");
                    if(fallback) t.font=fallback;
                }
                t.text=value;
                t.enabled=true;
                t.alignment=TextAlignmentOptions.Center;
            }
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
            // PriceTablet calls this only for the authored Home app cards. Keep
            // every mapped card visible when the modal reopens; do not create a
            // replacement button or alter the prefab hierarchy.
            if(controls.TryGetValue(key,out var control) && control)
                control.SetActive(true);
            return clicked==key;
        }
        internal bool HasPanel(string key)=>panels.ContainsKey(key);

        internal void BringPanelToFront(string key)
        {
            if(panels.TryGetValue(key,out var go) && go)
                go.transform.SetAsLastSibling();
        }

        internal void SetGameplayHudVisible(bool visible)
        {
            // Tablet is a modal authored panel. Keep it as the only visible
            // canvas layer while it is open; no duplicate runtime canvas is made.
            var persistentNames = new[]{
                "Yummy Dishes","Yummy Steps","Yummy KeyHint","FocusStack","Inventory","NextStepHint"};
            var transientNames = new[]{
                "Ingredient Selection","Yummy Tip","MouseHintBackdrop","MouseHintText","Hint Panel",
                "FocusBackdrop","FocusName","FocusAction","FocusNameCard"};
            foreach(var key in persistentNames)
                if(panels.TryGetValue(key,out var go) && go) go.SetActive(visible);
            if(!visible)
                foreach(var key in transientNames)
                    if(panels.TryGetValue(key,out var go) && go) go.SetActive(false);

            // A nested prefab can contain another object with the same name.
            // The dictionary intentionally keeps only one authored binding for
            // normal updates, but modal visibility must cover every instance;
            // otherwise the legacy material-name tooltip can leak through the
            // tablet from a different nested root.
            if(canvas)
            {
                foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    if(!t) continue;
                    if(Array.IndexOf(persistentNames,t.name)>=0)
                        t.gameObject.SetActive(visible);
                    else if(!visible && Array.IndexOf(transientNames,t.name)>=0)
                        t.gameObject.SetActive(false);
                }
            }

            // Some of these authored widgets are nested under a different
            // prefab root and the first-name dictionary can point at a sibling
            // rather than the live RectTransform. Hide the bound references as
            // well so the modal cannot leave an old order/material strip above
            // it. We never create or destroy a replacement here.
            if(!visible)
            {
                if(dishRow) dishRow.gameObject.SetActive(false);
                if(stepStrip) stepStrip.gameObject.SetActive(false);
                if(focusStack) focusStack.gameObject.SetActive(false);
                if(ingredientSelectionPanel) ingredientSelectionPanel.SetActive(false);
                if(tipGo) tipGo.SetActive(false);
                if(keyHintGo) keyHintGo.SetActive(false);
                if(nextStepHint) nextStepHint.SetActive(false);
            }
            else
            {
                // These two authored strips are persistent gameplay HUD. They
                // are restored by the same owner after the modal closes rather
                // than relying on whichever duplicate name happened to be
                // registered first.
                if(dishRow) dishRow.gameObject.SetActive(true);
                if(stepStrip) stepStrip.gameObject.SetActive(true);
            }
            if(!visible)
            {
                foreach(var cabinet in FindObjectsByType<Oisiku.IngredientCabinet>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                    cabinet.HideWorldCaptions();
            }
        }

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
                if(panels.TryGetValue(source,out var from) && from && from.TryGetComponent<Image>(out var image))
                    sprite=image.sprite;
                if(!sprite) sprite=ResolveTabletArt(source);
                originalArt[source]=sprite;
            }
            if(sprite) { img.sprite=sprite; img.enabled=true; }
        }

        Sprite ResolveTabletArt(string source)
        {
            if(string.IsNullOrEmpty(source)) return null;
            if(source.StartsWith("DishThumb",StringComparison.Ordinal) &&
               int.TryParse(source.Substring("DishThumb".Length),out var dishIndex))
                return MenuSprite(dishIndex);
            if(source.StartsWith("MatIcon",StringComparison.Ordinal) &&
               int.TryParse(source.Substring("MatIcon".Length),out var matIndex))
            {
                var row=counter && counter.kitchen && counter.kitchen.Ingredients!=null &&
                        matIndex<counter.kitchen.Ingredients.Length ? counter.kitchen.Ingredients[matIndex] : null;
                return row!=null ? IngSprite(row.ID) : null;
            }
            if(source.StartsWith("StockIcon",StringComparison.Ordinal) &&
               int.TryParse(source.Substring("StockIcon".Length),out var stockIndex))
            {
                if(stockIndex<counter.kitchen.MenuCount) return MenuSprite(stockIndex);
                var rawIndex=stockIndex-counter.kitchen.MenuCount;
                var rows=counter.kitchen.Ingredients;
                return rows!=null && rawIndex>=0 && rawIndex<rows.Length ? IngSprite(rows[rawIndex].ID) : null;
            }
            return null;
        }
        internal void Panel(string key,bool show)
        {
            if(panels.TryGetValue(key, out var go) && go && go.activeSelf!=show) go.SetActive(show);
        }

        void LateUpdate()
        {
            if(!initialized)
            {
                Start();
                if(!initialized) return;
            }
            bool tabletOpen=tablet && tablet.IsOpen;
            FitTabletToAvailableArea();
            MaintainTabletFocus(tabletOpen);
            tabletWasOpen=tabletOpen;
            SetGameplayHudVisible(!tabletOpen);
            if(Time.unscaledTime>=nextDish){ nextDish=Time.unscaledTime+0.4f; RefreshDishCards(); }
#if ENABLE_INPUT_SYSTEM
            bool gridKey=UnityEngine.InputSystem.Keyboard.current?.hKey.wasPressedThisFrame==true;
#else
            bool gridKey=Input.GetKeyDown(KeyCode.H);
#endif
            // 그리드는 조리 중에도 독립적인 배치 보조 기능이다. 주방 Busy를
            // 전역 잠금처럼 사용하면 H키가 무시되어 그리드가 고장난 것처럼 보인다.
            if(gridKey && layout && !input.atCounter && Time.timeScale>0)
                layout.ToggleGrid(input);
            Panel("Grid Eye Open",layout && layout.GridVisible);
            Panel("Grid Eye Closed",layout && !layout.GridVisible);
            AnimateCurrency();
            UpdateKeyHint();
            if(stepStrip && stepStrip.gameObject.activeSelf && stepsShown<stepStrip.childCount && Time.unscaledTime>=nextStep)
            { stepStrip.GetChild(stepsShown).gameObject.SetActive(true); stepsShown++; nextStep=Time.unscaledTime+0.22f; }
            if(nextStepHint)
            {
                var cabinet=counter && counter.kitchen && counter.kitchen.cooking
                    ? counter.kitchen.cooking.Cabinet : null;
                bool picking = cabinet && cabinet.IsPicking;
                bool ready = picking && cabinet.CanConfirmSelection;
                nextStepHint.SetActive(picking);
                if (nextStepKey) nextStepKey.text = ready ? "Space" : "···";
                if (nextStepLabel) nextStepLabel.text = ready ? "다음 단계" : "재료를 모두 담으세요";
                var image = nextStepHint.GetComponent<Image>();
                if (image) image.color = ready
                    ? new Color(0.10f,0.10f,0.11f,0.96f)
                    : new Color(0.06f,0.06f,0.07f,0.78f);
            }
            visible.Clear();
            Panel("Inventory",!tabletOpen && (!input.blocked || (layout && layout.Carrying)));
            Label("Aim","+");
            var prompt=input.FocusPrompt;
            // 입력 스캔과 HUD LateUpdate의 실행 순서가 바뀌는 프레임에도
            // 조준 데이터(FocusName/FocusAction)를 잃지 않는다.
            // 새 UI를 만들지 않고 BoxInput의 단일 상호작용 데이터만 복구한다.
            if(!prompt.Visible && (!string.IsNullOrEmpty(input.FocusName) || !string.IsNullOrEmpty(input.FocusAction)))
                prompt.Set(input.FocusName,input.FocusAction);
            if(!prompt.Visible && !string.IsNullOrWhiteSpace(input.Prompt))
                prompt.Set(string.IsNullOrWhiteSpace(input.FocusName)?"상호작용":input.FocusName,input.Prompt);
            // 소지물은 조준 레이가 아무것도 맞히지 않는 프레임에도 항상
            // 이름·내려놓기·던지기 카드를 유지한다. Scan()의 프레임 순서에
            // 의존하지 않고, 실제 bag 상태를 단일 기준으로 사용한다.
            if(!prompt.Visible && bag && bag.Held && bag.Held.kind!=BoxKind.Basket)
                prompt.Set(bag.Held.Label,"Q  내려놓기   ·   G  던지기");
            // 재료를 들고 있어도 현재 대상의 적재/내려놓기 행동은 계속 보여야
            // 한다. 카드 자체는 유효한 상호작용 프롬프트가 있을 때만 표시한다.
            bool showFocus=!tabletOpen && !input.blocked && prompt.Visible;
            // authored 한 장짜리 설명창은 끄고, 현재 상호작용 데이터의 행동 수만큼 카드만 렌더링한다.
            Panel("FocusBackdrop",false);
            Panel("FocusName",false);
            Panel("FocusAction",false);
            // 이름은 조준 대상 위에만 표시한다. 하단 설명 카드는 실제 키가
            // 있는 상호작용일 때만 표시한다.
            bool showName=prompt.TargetName.Length>0 && prompt.TargetName!="가구" && input.HasFocusPoint;
            bool showStack=showFocus || showName;
            if(focusStack) focusStack.gameObject.SetActive(!tabletOpen && showStack);
            Panel("FocusNameCard",showName);
            if(panels.TryGetValue("FocusNameCard",out var nameCard) && nameCard)
            {
                var value=nameCard.transform.Find("FocusNameValue")?.GetComponent<Text>();
                if(value)
                {
                    value.font=hudFont;
                    value.text=prompt.TargetName;
                    value.enabled=showName;
                    ResizeFocusCard(value,nameCard,false);
                }
                PositionFocusNameCard(nameCard.GetComponent<RectTransform>());
            }
            for(int i=0;i<focusActionCards.Count;i++)
            {
                var actionCard=focusActionCards[i];
                if(!actionCard) continue;
                var value=actionCard.transform.Find("FocusActionValue"+i)?.GetComponent<Text>();
                bool actionVisible=showFocus && i<prompt.Actions.Count;
                actionCard.SetActive(actionVisible);
                if(value && actionVisible)
                {
                    var data=prompt.Actions[i];
                    var description=data.Description;
                    if(!string.IsNullOrWhiteSpace(prompt.TargetName) &&
                       description.StartsWith(prompt.TargetName,StringComparison.Ordinal))
                        description=description.Substring(prompt.TargetName.Length).Trim(' ','·','-');
                    value.font=hudFont; value.text=description; value.enabled=true;
                    ResizeFocusCard(value,actionCard,true);
                    var keyIcon=value.transform.parent.Find("FocusKeyIcon");
                    var key=keyIcon?.Find("Key")?.GetComponent<Text>();
                    var keyImage=keyIcon?.GetComponent<Image>();
                    bool mouseKey=data.Key=="LMB" || data.Key=="RMB";
                    if(key)
                    {
                        key.font=hudFont;
                        key.text=mouseKey?"":data.Key;
                        key.enabled=data.Key.Length>0 && !mouseKey;
                        key.gameObject.SetActive(data.Key.Length>0 && !mouseKey);
                    }
                    if(keyIcon)
                    {
                        keyIcon.gameObject.SetActive(data.Key.Length>0);
                        if(keyImage)
                        {
                            keyImage.sprite=mouseKey?MouseSprite(data.Key=="RMB"):RoundedSprite();
                            keyImage.color=mouseKey?Color.white:new Color(0.86f,0.88f,0.91f,1f);
                            keyImage.preserveAspect=mouseKey;
                        }
                        var keyRect=keyIcon.GetComponent<RectTransform>();
                        if(keyRect) keyRect.sizeDelta=mouseKey?new Vector2(26f,36f):new Vector2(34f,30f);
                        var tr=value.rectTransform;
                        if(data.Key.Length>0)
                        {
                            tr.anchorMin=tr.anchorMax=new Vector2(0f,0.5f); tr.pivot=new Vector2(0f,0.5f);
                            tr.anchoredPosition=new Vector2(54f,0f);
                            var cardRt=actionCard.GetComponent<RectTransform>();
                            var cardWidth=cardRt ? cardRt.rect.width : 150f;
                            tr.sizeDelta=new Vector2(Mathf.Max(40f,cardWidth-66f),42f);
                        }
                        else
                        {
                            tr.anchorMin=Vector2.zero; tr.anchorMax=Vector2.one;
                            tr.offsetMin=new Vector2(14f,0f); tr.offsetMax=new Vector2(-14f,0f);
                        }
                    }
                }
            }
            // 이름 → 행동 0 → 행동 1 순서를 고정한다. 매 프레임 역순으로
            // 재배치하면 카드가 프롬프트마다 뒤집혀 보이는 문제가 생긴다.
            if(nameCard) nameCard.transform.SetAsLastSibling();
            for(int i=0;i<focusActionCards.Count;i++)
                if(focusActionCards[i]) focusActionCards[i].transform.SetAsLastSibling();
            // FocusStack 위치는 BuildFocusCards에서 고정한다. 조준 대상의
            // 화면 좌표로 매 프레임 이동시키지 않아 카드가 튀지 않게 한다.
            // 우측 고정 마우스 안내는 제거한다. 설명은 조준 대상의 포커스 카드에서만
            // 해당 오브젝트의 키와 행동으로 표시해야 하며, 화면을 상시 점유하면 안 된다.
            Panel("MouseHintBackdrop",false);
            Panel("MouseHintText",false);
            // 맥락 키 프롬프트만(오브젝트 볼 때만) — 상시 튜토리얼(kitchen.Guide)은 HUD에서 제거.
            Panel("Hint Panel",false); // World-anchored keycap replaces the persistent bottom help strip.
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                var item=bag.At(i);
                if(inventorySlots!=null && inventorySlots[i]) inventorySlots[i].SetActive(!input.blocked || (layout && layout.Carrying));
                bool selected=bag.Selected==i;
                if(slotOutlines!=null && slotOutlines[i]) slotOutlines[i].enabled=selected;
                if(slotBackgrounds!=null && slotBackgrounds[i])
                {
                    // 프리팹의 모양·알파·기본색은 유지하고 선택 상태만 표시한다.
                    // 키캡 Image에는 손대지 않는다.
                    var baseColor=slotBaseColors[i];
                    slotBackgrounds[i].color=selected
                        ? Color.Lerp(baseColor,new Color(0.96f,0.78f,0.28f,baseColor.a),0.22f)
                        : baseColor;
                }
                if(slotKeyLabels!=null && slotKeyLabels[i])
                {
                    // 번호 문자열만 슬롯 인덱스와 동기화한다. RectTransform·색상·폰트·정렬은
                    // 프리팹 직렬화 값을 그대로 둔다.
                    slotKeyLabels[i].text=(i+1).ToString();
                }
                if(slotIcons!=null && slotIcons[i])
                {
                    var sp=SlotIcon(item);
                    slotIcons[i].preserveAspect=true;
                    slotIcons[i].color=Color.white;
                    slotIcons[i].sprite=sp;
                    slotIcons[i].enabled=sp;
                    slotIcons[i].gameObject.SetActive(true);
                }
            }
            if(counter) counter.RefreshUI(this);
            if(tablet) tablet.RefreshUI(this);
            foreach(var entry in controls)
            {
                if(entry.Key=="MouseHintText" || entry.Key=="MouseHintBackdrop" || entry.Key=="FocusName" || entry.Key=="FocusAction") continue;
                // FocusStack의 authored 카드 텍스트는 LateUpdate에서 직접
                // show/hide한다. 일반 Label visibility 정리 루프가 카드 자식
                // 텍스트를 숨기면 설명창이 매 프레임 다시 사라진다.
                if(entry.Key.StartsWith("Focus",System.StringComparison.Ordinal)) continue;
                if(focusStack && entry.Value && entry.Value.transform.IsChildOf(focusStack)) continue;
                if(entry.Key=="Reputation" || entry.Key=="Yummy Currency" || entry.Key=="Currency" || entry.Key=="Coin" ||
                   entry.Key=="Inventory" || entry.Key.StartsWith("Slot ") || entry.Key.StartsWith("Item") ||
                   entry.Key.StartsWith("KeyNumber") || entry.Key.StartsWith("KeyCapBackground")) continue;
                if(!entry.Value) continue;
                bool show=visible.Contains(entry.Key);
                if(entry.Value.activeSelf!=show) entry.Value.SetActive(show);
            }
            clicked=null;
        }
    }
}
