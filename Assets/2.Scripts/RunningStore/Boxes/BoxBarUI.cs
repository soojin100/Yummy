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
        Text currencyRuntime;
        RectTransform currencyChip, coinRt;
        string lastCurrency="";
        RectTransform dishRow, dishContent;
        ScrollRect dishScroll;
        RectTransform focusStack;
        Image[] slotIcons;
        GameObject[] inventorySlots;
        Text[] slotKeyLabels;
        Outline[] slotOutlines;
        readonly List<GameObject> focusActionCards = new List<GameObject>();
        string dishSig="";
        float nextDish;
        int trackedId;                       // 추적 중인 요리(클릭) — 0이면 없음
        RectTransform stepStrip;             // 추적 요리의 조리 단계 띠
        GameObject tipGo; RectTransform tipRt; Text tip;  // 재료 이름 호버 툴팁
        GameObject keyHintGo; RectTransform keyHintRt; Image keyHintCap, keyHintMouse; Text keyHintLabel; // 상호작용 키 아이콘(대상 위치)
        Font hudFont;
        int stepsShown; float nextStep;      // 단계 순차 표시 상태
        bool initialized;
        RiceIngredientTable ingTable;
        RiceCakeTable riceTable;
        // DESIGN.md spacing/icon tokens; card height is two --space-16 units.
        // 주문 행: 좌측 요리 아이콘, 우측 재료 아이콘을 가로로 읽고 주문은 세로로 쌓는다.
        const float CardH=84f, CardPad=10f, DishSize=64f, IngSize=30f, IngGap=4f, CardGap=8f;
        const float QuantityWidth=76f;
        RiceCakeTable.Row lastStepRecipe;
        int lastStepIndex=-2; // 과제3: 직전에 강조 표시한 단계 인덱스(-1=없음, -2=미초기화)
        FiveBoxInventory bag;
        BoxInput input;
        TakeoutCounter counter;
        PriceTablet tablet;
        ShopLayout layout;
        void Start()
        {
            if(initialized) return;
            bag=GetComponent<FiveBoxInventory>();
            input=GetComponent<BoxInput>();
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
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
            {
                // 씬 안에는 여러 개의 Caption/Summary가 존재할 수 있다.
                // 마지막 항목으로 덮어쓰면 실행 순서와 프리팹 임포트 상태에 따라 HUD가 달라진다.
                // 이름 기반 바인딩은 최초의 authored 항목 하나만 고정하고 중복 항목은 건드리지 않는다.
                if(!panels.ContainsKey(t.name)) panels.Add(t.name,t.gameObject);
            }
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
                if(button && key=="Tab2" && tablet && HasPanel("PadHome"))
                    RegisterInteraction(button.gameObject,key,tablet.NavigateBack);
                else if(button) RegisterInteraction(button.gameObject,key);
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
                if(eyeButton) RegisterInteraction(eyeButton.gameObject,null,()=>layout.ToggleGrid(input));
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
            foreach(var candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if(!candidate) continue;
                if(candidate.name=="StoreUI") return candidate;
                if(candidate.transform.parent && candidate.transform.parent.name=="RiceShopCanvas")
                    fallback=candidate;
            }
            return fallback;
        }

        Font FindAuthoredHudFont()
        {
            if(!canvas) return null;
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
                if(text && text.font && text.font.name!="Arial") return text.font;
            return null;
        }

        // 인벤토리 각 칸의 왼쪽 아래에 1~5 키캡을 고정한다. 기존 숫자 Text는 재사용하고
        // 배경 Image만 보강하므로 슬롯/아이템 바인딩과 사용자의 프리팹 수정을 건드리지 않는다.
        void StyleInventoryKeycaps()
        {
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                // Inventory.prefab의 KeyNumber 오브젝트가 키캡의 단일 소스다.
                // Item 텍스트를 런타임에 키캡으로 재구성하면 편집 화면과 Play 화면이 달라진다.
                if(!panels.TryGetValue("KeyNumber"+(i+1), out var go) || !go) continue;
                var rt = go.GetComponent<RectTransform>();
                var text = go.GetComponent<Text>();
                if(!rt || !text) continue;
                var bgGo = panels.TryGetValue("Highlight"+i, out var highlight) ? highlight : null;
                var bg = bgGo ? bgGo.GetComponent<Image>() : null;
                // 키캡 배경은 Inventory.prefab의 별도 Highlight 자식이다.
                // Play에서 새 Image를 만들거나 RectTransform을 바꾸지 않는다.
                if(bg)
                {
                    if(!bg.sprite)
                    {
                        bg.sprite = RoundedSprite();
                        bg.type = Image.Type.Simple;
                    }
                    bg.raycastTarget = false;
                }
                if(!text.font) text.font = hudFont;
                text.raycastTarget = false;
                // Item 텍스트는 슬롯 설명용 잔재이므로 키캡과 중복 표시하지 않는다.
                if(panels.TryGetValue("Item"+i, out var item) && item) item.SetActive(false);
            }
        }

        // Button.onClick 대신 EventTrigger로 클릭/호버를 등록한다(과제A: 중복등록 방지 위해 전면 치환).
        // key가 있으면 clicked=key(+hoveredKey 추적)로 기존 Button()/AuthoredButton() 판정과 호환.
        // onClickOverride가 주어지면 key 판정 대신 그 콜백을 직접 호출(Yummy Grid Eye 등 1회성 버튼용).
        void RegisterInteraction(GameObject go,string key,System.Action onClickOverride=null)
        {
            if(!go) return;
            var trigger=go.GetComponent<EventTrigger>();
            if(!trigger) trigger=go.AddComponent<EventTrigger>();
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
            var keys=new Text[FiveBoxInventory.Capacity];
            var outlines=new Outline[FiveBoxInventory.Capacity];
            var slotObjects=new GameObject[FiveBoxInventory.Capacity];
            for(int i=0;i<slots.Count;i++)
            {
                var icon=FindChildWithPrefix(slots[i],"SlotIcon")?.GetComponent<Image>();
                var key=FindChildWithPrefix(slots[i],"KeyNumber")?.GetComponent<Text>();
                if(!icon || !key) return false;
                icons[i]=icon; keys[i]=key; outlines[i]=slots[i].GetComponent<Outline>(); slotObjects[i]=slots[i].gameObject;
            }
            slotIcons=icons; slotKeyLabels=keys; slotOutlines=outlines; inventorySlots=slotObjects;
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
            // 중첩 프리팹/구형 Canvas가 같은 이름을 가진 경우에도 실제 통화 칩을 선택한다.
            if(!currencyChip || currencyChip.GetComponentsInChildren<Text>(true).Length==0)
            {
                foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    if(t.name!="Yummy Currency") continue;
                    var candidate=t.GetComponent<RectTransform>();
                    if(candidate && candidate.GetComponentsInChildren<Text>(true).Length>0)
                    { currencyChip=candidate; break; }
                }
            }
            if(currencyChip && !currencyLabel)
                currencyLabel=currencyChip.GetComponentInChildren<Text>(true);
            if(panels.TryGetValue("Yummy Dishes", out var dr) && dr) dishRow = dr.GetComponent<RectTransform>();
            if(panels.TryGetValue("Yummy Steps", out var ss) && ss){ stepStrip = ss.GetComponent<RectTransform>(); stepStrip.gameObject.SetActive(false); }
            if(panels.TryGetValue("Yummy Tip", out var tp) && tp)
            {
                tipGo = tp; tipRt = tp.GetComponent<RectTransform>();
                if(panels.TryGetValue("TipText", out var tt) && tt) tip = tt.GetComponent<Text>();
                tipGo.SetActive(false);
            }
            // authored HUD 텍스트는 Start 폰트보정에서 제외되므로 bind 시 런타임 폰트를 강제 지정(빈 폰트→안 보임 방지).
            if(currencyLabel)
            {
                if(!currencyLabel.font) currencyLabel.font = hudFont;
            }
            SetCurrencyDisplay(counter.Balance.ToString("N0"));
            if(tip && !tip.font) tip.font = hudFont;
            // Authored HUD is the single visual source of truth. Do not restyle,
            // resize, reposition, or hide scene/prefab elements when entering
            // Play; that made the debug screen differ from the edited screen.
            // Focus cards are the only runtime-owned elements because their
            // count depends on the currently focused interaction.
            BuildFocusCards();
            if(panels.TryGetValue("Yummy KeyHint", out var kh) && kh)
            {
                keyHintGo = kh; keyHintRt = kh.GetComponent<RectTransform>();
                if(panels.TryGetValue("KeyCap", out var cap) && cap) keyHintCap = cap.GetComponent<Image>();
                if(panels.TryGetValue("KeyCapText", out var ck) && ck)
                {
                    keyHintLabel = ck.GetComponent<Text>();
                    if(keyHintLabel){ keyHintLabel.font = hudFont; keyHintLabel.color = Color.white; }
                }
                if(panels.TryGetValue("KeyMouse", out var mo) && mo) keyHintMouse = mo.GetComponent<Image>();
                keyHintGo.SetActive(false);
            }
            dishSig = "\uFFFF"; // 강제 1회 재구성
            RefreshDishCards();
            initialized=true;
        }

        // 씬에 이미 있는 상호작용 안내와 평판을 둥근 반투명 칩으로 정리한다.
        // 오브젝트를 삭제·재생성하지 않고 Image/RectTransform 속성만 보강한다.
        void StyleAuthoredHudPanels()
        {
            foreach(var key in new[]{"Yummy Currency","MouseHintBackdrop","FocusBackdrop"})
            {
                if(!panels.TryGetValue(key,out var go) || !go) continue;
                var image = go.GetComponent<Image>();
                if(!image) continue;
                if(!image.sprite)
                {
                    image.sprite = RoundedSprite();
                    image.type = Image.Type.Simple;
                }
                image.raycastTarget = false;
            }
            BuildFocusCards();
            for(int i=1;i<=FiveBoxInventory.Capacity;i++)
            {
                if(!panels.TryGetValue("Slot "+i,out var slot) || !slot) continue;
                var image=slot.GetComponent<Image>();
                if(!image) continue;
                if(!image.sprite)
                {
                    image.sprite=InventorySlotSprite();
                    image.type=Image.Type.Simple;
                }
                image.raycastTarget=false;
                // 슬롯의 위치·크기는 Inventory.prefab이 단일 기준이다.
                // Play 시작 때 씬 좌표를 다시 덮어쓰지 않아 편집 화면과 디버깅 화면을 동일하게 유지한다.
                if(panels.TryGetValue("Highlight"+(i-1),out var legacyHighlight) && legacyHighlight)
                    legacyHighlight.SetActive(true);
                var outline=slot.GetComponent<Outline>() ?? slot.AddComponent<Outline>();
                outline.effectColor=new Color(0.96f,0.78f,0.28f,0.95f);
                outline.effectDistance=new Vector2(2.5f,-2.5f);
                outline.useGraphicAlpha=true;
                outline.enabled=false;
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
            if(repText)
            {
                repText.font=hudFont; repText.color=new Color(0.96f,0.97f,0.98f,1f);
                repText.alignment=TextAnchor.MiddleCenter; repText.fontSize=22;
            }
            var parent = reputation.transform.parent as RectTransform;
            if(!parent) return;
            var back = parent.Find("ReputationBack");
            // 평점 배경은 씬에 authored된 단일 오브젝트만 사용한다.
            // Play 때 없는 오브젝트를 생성하면 편집 화면과 실행 화면이 달라지고 중복 HUD가 생긴다.
            if(back && back.TryGetComponent<Image>(out var existingBack))
            {
                existingBack.sprite = RoundedSprite();
                existingBack.type = Image.Type.Simple;
                existingBack.rectTransform.sizeDelta=new Vector2(140f,48f);
            }
            if(repText)
            {
                reputation.SetActive(true);
                var rrt=repText.rectTransform;
                rrt.sizeDelta=new Vector2(140f,48f);
            }
            var reputationPanel = back ? back.GetComponent<RectTransform>() : reputation.GetComponent<RectTransform>();
            AlignReputationToCurrency(reputationPanel, repText ? repText.rectTransform : null);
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
            var stack=root.Find("FocusStack") as RectTransform;
            if(!stack)
            {
                stack=new GameObject("FocusStack",typeof(RectTransform),typeof(UnityEngine.UI.VerticalLayoutGroup)).GetComponent<RectTransform>();
                stack.SetParent(root,false);
                var layout=stack.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                layout.spacing=8f;
                layout.childAlignment=TextAnchor.LowerCenter;
                layout.childControlWidth=false;
                layout.childControlHeight=false;
                layout.childForceExpandWidth=false;
                layout.childForceExpandHeight=false;
            }
            focusStack=stack;
            focusStack.anchorMin=focusStack.anchorMax=new Vector2(.5f,0f);
            focusStack.pivot=new Vector2(.5f,0f);
            focusStack.anchoredPosition=new Vector2(0f,92f);
            focusStack.sizeDelta=new Vector2(520f,220f);
            var nameCard=EnsureFocusCard(focusStack,"FocusNameCard","FocusNameValue",Vector2.zero,new Vector2(360f,48f),false);
            panels["FocusNameCard"]=nameCard.gameObject;
            focusActionCards.Clear();
              // Keep one authored card set alive for the whole scene. Content and
              // visibility change with the target; cards are never created in LateUpdate.
              for(int i=0;i<3;i++)
              {
                  var actionText=EnsureFocusCard(focusStack,"FocusActionCard"+i,"FocusActionValue"+i,
                      Vector2.zero,new Vector2(420f,52f),true);
                  var actionCard=actionText.transform.parent.gameObject;
                  actionCard.SetActive(false);
                  focusActionCards.Add(actionCard);
                  panels["FocusActionCard"+i]=actionCard;
              }
            nameCard.transform.SetAsLastSibling();
        }

        Text EnsureFocusCard(RectTransform root,string cardName,string textName,Vector2 pos,Vector2 size,bool withKey)
        {
            var existing=root.Find(cardName);
            Image panel=existing?existing.GetComponent<Image>():null;
            if(!panel) panel=NewPanel(cardName,root,RoundedSprite(),new Color(0.055f,0.065f,0.075f,0.88f));
            panel.sprite=RoundedSprite(); panel.type=Image.Type.Simple; panel.color=new Color(0.055f,0.065f,0.075f,0.88f);
            var prt=panel.rectTransform;
            prt.anchorMin=prt.anchorMax=new Vector2(0.5f,0f); prt.pivot=new Vector2(0.5f,0.5f);
            prt.anchoredPosition=pos; prt.sizeDelta=size;
            var layoutElement=panel.GetComponent<UnityEngine.UI.LayoutElement>() ?? panel.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            layoutElement.preferredWidth=size.x;
            layoutElement.preferredHeight=size.y;
            var text=panel.transform.Find(textName)?.GetComponent<Text>();
            if(!text) text=NewText(textName,prt,hudFont,new Color(0.96f,0.97f,0.98f,1f),20,TextAnchor.MiddleCenter);
            text.font=hudFont; text.color=new Color(0.96f,0.97f,0.98f,1f); text.enabled=true;
            var tr=text.rectTransform;
            if(withKey)
            {
                var key=prt.Find("FocusKeyIcon")?.GetComponent<Image>();
                if(!key) key=NewImage("FocusKeyIcon",prt,RoundedSprite(),new Color(0.86f,0.88f,0.91f,1f));
                key.type=Image.Type.Simple; key.raycastTarget=false;
                var krt=key.rectTransform; krt.anchorMin=krt.anchorMax=new Vector2(0f,0.5f); krt.pivot=new Vector2(0.5f,0.5f);
                krt.anchoredPosition=new Vector2(28f,0f); krt.sizeDelta=new Vector2(34f,30f);
                var kt=key.transform.Find("Key")?.GetComponent<Text>();
                if(!kt) kt=NewText("Key",krt,hudFont,new Color(0.05f,0.06f,0.07f,1f),17,TextAnchor.MiddleCenter);
                kt.font=hudFont; kt.text=""; kt.color=new Color(0.05f,0.06f,0.07f,1f); kt.enabled=true; Stretch(kt.rectTransform);
                tr.anchorMin=tr.anchorMax=new Vector2(0f,0.5f); tr.pivot=new Vector2(0f,0.5f);
                tr.anchoredPosition=new Vector2(54f,0f); tr.sizeDelta=new Vector2(size.x-66f,42f);
            }
            else
            {
                tr.anchorMin=Vector2.zero; tr.anchorMax=Vector2.one; tr.offsetMin=new Vector2(14f,0f); tr.offsetMax=new Vector2(-14f,0f);
            }
            panel.gameObject.SetActive(false);
            return text;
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
            if(!labels.TryGetValue(key,out var label) || !label)
            {
                // 프리팹이 임포트될 때 초기 캐시보다 늦게 자식이 연결되는
                // 경우를 위해, 매 프레임 생성하지 않고 최초 1회만 재탐색한다.
                // 기존 authored Text만 사용하므로 중복 UI를 만들지 않는다.
                if(canvas)
                    foreach(var candidate in canvas.GetComponentsInChildren<Text>(true))
                        if(candidate && candidate.name==key)
                        {
                            label=candidate;
                            labels[key]=label;
                            break;
                        }
                if(!label)
                {
                    if(missing.Add(key)) Debug.LogWarning($"Shop Canvas에서 {key} 텍스트 연결을 확인하세요.",canvas);
                    return;
                }
            }
            visible.Add(key);
            label.text=value;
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
            if(!panels.TryGetValue(key, out var go) || !go || go.activeSelf==show) return;
            if(show && key=="Tablet") go.transform.SetAsLastSibling();
            go.SetActive(show);
        }

        void LateUpdate()
        {
            if(!initialized)
            {
                Start();
                if(!initialized) return;
            }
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
            var prompt=input.FocusPrompt;
            // 입력 스캔과 HUD LateUpdate의 실행 순서가 바뀌는 프레임에도
            // 조준 데이터(FocusName/FocusAction)를 잃지 않는다.
            // 새 UI를 만들지 않고 BoxInput의 단일 상호작용 데이터만 복구한다.
            if(!prompt.Visible && (!string.IsNullOrEmpty(input.FocusName) || !string.IsNullOrEmpty(input.FocusAction)))
                prompt.Set(input.FocusName,input.FocusAction);
            if(!prompt.Visible && !string.IsNullOrWhiteSpace(input.Prompt))
                prompt.Set(string.IsNullOrWhiteSpace(input.FocusName)?"상호작용":input.FocusName,input.Prompt);
            // 재료를 들고 있어도 현재 대상의 적재/내려놓기 행동은 계속 보여야
            // 한다. 카드 자체는 유효한 상호작용 프롬프트가 있을 때만 표시한다.
            bool showFocus=!input.blocked && prompt.Visible;
            // authored 한 장짜리 설명창은 끄고, 현재 상호작용 데이터의 행동 수만큼 카드만 렌더링한다.
            Panel("FocusBackdrop",false);
            Panel("FocusName",false);
            Panel("FocusAction",false);
            Panel("FocusNameCard",showFocus && prompt.TargetName.Length>0);
            while(focusActionCards.Count<prompt.Actions.Count)
            {
                int i=focusActionCards.Count;
                var actionText=EnsureFocusCard(focusStack?focusStack:(RectTransform)canvas.transform,"FocusActionCard"+i,"FocusActionValue"+i,
                    Vector2.zero,new Vector2(420f,52f),true);
                var actionCard=actionText.transform.parent.gameObject;
                focusActionCards.Add(actionCard);
                panels["FocusActionCard"+i]=actionCard;
            }
            if(panels.TryGetValue("FocusNameCard",out var nameCard) && nameCard)
            {
                var value=nameCard.transform.Find("FocusNameValue")?.GetComponent<Text>();
                if(value){value.font=hudFont; value.text=prompt.TargetName; value.enabled=showFocus && prompt.TargetName.Length>0;}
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
                    value.font=hudFont; value.text=data.Description; value.enabled=true;
                    var keyIcon=value.transform.parent.Find("FocusKeyIcon");
                    var key=keyIcon?.Find("Key")?.GetComponent<Text>();
                    if(key) key.text=data.Key;
                    if(keyIcon)
                    {
                        keyIcon.gameObject.SetActive(data.Key.Length>0);
                        var tr=value.rectTransform;
                        if(data.Key.Length>0)
                        {
                            tr.anchorMin=tr.anchorMax=new Vector2(0f,0.5f); tr.pivot=new Vector2(0f,0.5f);
                            tr.anchoredPosition=new Vector2(54f,0f); tr.sizeDelta=new Vector2(354f,42f);
                        }
                        else
                        {
                            tr.anchorMin=Vector2.zero; tr.anchorMax=Vector2.one;
                            tr.offsetMin=new Vector2(14f,0f); tr.offsetMax=new Vector2(-14f,0f);
                        }
                    }
                }
            }
            if(nameCard && nameCard.activeSelf) nameCard.transform.SetAsLastSibling();
            for(int i=focusActionCards.Count-1;i>=0;i--)
                if(focusActionCards[i] && focusActionCards[i].activeSelf) focusActionCards[i].transform.SetAsLastSibling();
            // 우측 고정 마우스 안내는 제거한다. 설명은 조준 대상의 포커스 카드에서만
            // 해당 오브젝트의 키와 행동으로 표시해야 하며, 화면을 상시 점유하면 안 된다.
            Panel("MouseHintBackdrop",false);
            Panel("MouseHintText",false);
            Panel("PlacementHelpPanel",layout.Carrying);
            if(layout.Carrying) Label("PlacementHelp",layout.Hint);
            // 맥락 키 프롬프트만(오브젝트 볼 때만) — 상시 튜토리얼(kitchen.Guide)은 HUD에서 제거.
            Panel("Hint Panel",false); // World-anchored keycap replaces the persistent bottom help strip.
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                var item=bag.At(i);
                if(inventorySlots!=null && inventorySlots[i]) inventorySlots[i].SetActive(!input.blocked || layout.Carrying);
                if(slotOutlines!=null && slotOutlines[i]) slotOutlines[i].enabled=bag.Selected==i;
                if(slotKeyLabels!=null && slotKeyLabels[i])
                {
                    slotKeyLabels[i].font=hudFont;
                    slotKeyLabels[i].text=(i+1).ToString();
                }
                if(slotIcons!=null && slotIcons[i]){ var sp=SlotIcon(item); slotIcons[i].sprite=sp; slotIcons[i].enabled=sp; }
            }
            counter.RefreshUI(this);
            tablet.RefreshUI(this);
            foreach(var entry in controls)
            {
                if(entry.Key=="MouseHintText" || entry.Key=="MouseHintBackdrop" || entry.Key=="FocusName" || entry.Key=="FocusAction") continue;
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
