using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using RainbowBridge;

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
        string clicked;
        Text currencyLabel;
        RectTransform currencyChip, coinRt;
        string lastCurrency="";
        float curPunch, coinPhase;
        RectTransform dishRow;
        Image[] slotIcons;
        string dishSig="";
        float nextDish;
        int trackedId;                       // 추적 중인 요리(클릭) — 0이면 없음
        RectTransform stepStrip;             // 추적 요리의 조리 단계 띠
        GameObject tipGo; RectTransform tipRt; Text tip;  // 재료 이름 호버 툴팁
        Font hudFont;
        int stepsShown; float nextStep;      // 단계 순차 표시 상태
        RiceIngredientTable ingTable;
        const float CardH=80f, CardPad=8f, DishSize=52f, IngSize=30f, IngGap=5f, CardGap=10f;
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
                var key=text.name;
                if(!text.font || text.font.name=="LegacyRuntime" || text.font.name=="Arial")
                    text.font=font?font:counter.font;
                labels.Add(key,text);
                var button=text.transform.parent.GetComponent<Button>();
                controls[key]=button?button.gameObject:text.gameObject;
                if(button) button.onClick.AddListener(()=>clicked=key);
            }
            BuildSlotIcons();
            BuildTopHud();
        }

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

        static Sprite SlotIcon(CarryBox box)
        {
            if(!box) return null;
            var id = box.itemId;
            if(string.IsNullOrEmpty(id)) return null;
            if(id.StartsWith("rice:") && int.TryParse(id.Substring(5), out var d)) return Resources.Load<Sprite>("MenuArt/"+d);
            if(id.StartsWith("raw:") && int.TryParse(id.Substring(4), out var g)) return Resources.Load<Sprite>("MenuArt/ing_"+g);
            return null;
        }
        internal void Label(string key,string value)
        {
            if(key=="Status"){ if(currencyLabel){ if(value!=lastCurrency){ lastCurrency=value; curPunch=1f; } currencyLabel.text=value; } return; }
            visible.Add(key);
            if(labels.TryGetValue(key,out var l)) l.text=value;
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

            // 좌상단 요리카드 컨테이너 — 재고 있는 요리만 동적으로 채운다.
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

            RefreshDishCards();
        }

        // 재고 있는 진열대를 훑어, 요리별로 아이콘 전용 카드 1장을 가로로 배치한다(재고 변동 시에만 재구성).
        void RefreshDishCards()
        {
            if(!dishRow) return;
            var inStock = new SortedDictionary<int, RiceCakeTable.Row>();
            foreach(var slot in FindObjectsByType<DisplaySlot>(FindObjectsSortMode.None))
            {
                if(slot.Count<=0 || !slot.pricing) continue;
                var row = slot.pricing.Recipe(slot.ItemId);
                if(row==null) continue;
                inStock[row.DisplayOrder*10000 + row.ID] = row;
            }
            var sb = new System.Text.StringBuilder();
            foreach(var kv in inStock) sb.Append(kv.Value.ID).Append(',');
            string sig = sb.ToString();
            if(sig==dishSig) return;
            dishSig = sig;

            RiceCakeTable.Row trackedRow = null;
            foreach(var kv in inStock) if(kv.Value.ID==trackedId) trackedRow = kv.Value;
            if(trackedId!=0 && trackedRow==null) trackedId = 0; // 재고에서 빠지면 추적 해제

            for(int i=dishRow.childCount-1;i>=0;i--) Destroy(dishRow.GetChild(i).gameObject);
            var rounded = RoundedSprite();
            float x = 24f;
            foreach(var kv in inStock) BuildDishCard(kv.Value, rounded, ref x);
            BuildStepStrip(trackedRow);
        }

        void BuildDishCard(RiceCakeTable.Row r, Sprite rounded, ref float x)
        {
            var ids = r.GramsPerTray!=null ? new List<int>(r.GramsPerTray.Keys) : new List<int>();
            float cardW = CardPad + DishSize + CardPad + ids.Count*IngSize + Mathf.Max(0,ids.Count-1)*IngGap + CardPad;

            var card = NewPanel("Dish "+r.ID, dishRow, rounded, Hanji);
            card.raycastTarget = true;                                   // 클릭으로 추적
            card.color = (r.ID==trackedId) ? new Color(1f,0.90f,0.72f) : Color.white; // 추적 중 강조
            int capRid = r.ID;
            OnPointer(card.gameObject, EventTriggerType.PointerClick, _=>ToggleTrack(capRid));
            var dr = card.rectTransform;
            dr.anchorMin = dr.anchorMax = new Vector2(0,1); dr.pivot = new Vector2(0,1);
            dr.anchoredPosition = new Vector2(x, -24f); dr.sizeDelta = new Vector2(cardW, CardH);
            x += cardW + CardGap;

            var icon = NewImage("DishIcon", dr, Resources.Load<Sprite>("MenuArt/"+r.ID), Color.white);
            var it = icon.rectTransform;
            it.anchorMin = it.anchorMax = new Vector2(0,0.5f); it.pivot = new Vector2(0,0.5f);
            it.anchoredPosition = new Vector2(CardPad, 0); it.sizeDelta = new Vector2(DishSize, DishSize);

            float ix = CardPad + DishSize + CardPad;
            foreach(var id in ids)
            {
                var ic = NewImage("Ing"+id, dr, Resources.Load<Sprite>("MenuArt/ing_"+id), Color.white);
                ic.raycastTarget = true;                                 // 호버 시 이름 툴팁
                int capId = id;
                OnPointer(ic.gameObject, EventTriggerType.PointerEnter, _=>ShowTip(IngName(capId), ic.rectTransform));
                OnPointer(ic.gameObject, EventTriggerType.PointerExit, _=>HideTip());
                var irt = ic.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0,0.5f); irt.pivot = new Vector2(0,0.5f);
                irt.anchoredPosition = new Vector2(ix, 0); irt.sizeDelta = new Vector2(IngSize, IngSize);
                ix += IngSize + IngGap;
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
            _ => s.ToString()
        };
        // 추적 요리의 조리 단계를 순서대로 칩으로 깔아 둔다(처음엔 숨김 → 순차 표시).
        void BuildStepStrip(RiceCakeTable.Row row)
        {
            if(!stepStrip) return;
            for(int i=stepStrip.childCount-1;i>=0;i--) Destroy(stepStrip.GetChild(i).gameObject);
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
        void LateUpdate()
        {
            if(Time.unscaledTime>=nextDish){ nextDish=Time.unscaledTime+0.4f; RefreshDishCards(); }
            AnimateCurrency();
            if(stepStrip && stepStrip.gameObject.activeSelf && stepsShown<stepStrip.childCount && Time.unscaledTime>=nextStep)
            { stepStrip.GetChild(stepsShown).gameObject.SetActive(true); stepsShown++; nextStep=Time.unscaledTime+0.22f; }
            visible.Clear();
            Panel("Inventory",!input.blocked || layout.Carrying);
            Label("Aim","+");
            // 맥락 키 프롬프트만(오브젝트 볼 때만) — 상시 튜토리얼(kitchen.Guide)은 HUD에서 제거.
            string hint=layout.Carrying?layout.Hint:string.IsNullOrEmpty(input.Message)?input.Prompt:input.Message;
            Panel("Hint Panel",!string.IsNullOrEmpty(hint));
            Label("Hint",hint);
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                var item=bag.At(i);
                Panel("Highlight"+i,bag.Selected==i);
                Label("Item"+i,(i+1).ToString()); // 글자 제거 — 번호만, 내용은 아이콘으로.
                if(slotIcons!=null && slotIcons[i]){ var sp=SlotIcon(item); slotIcons[i].sprite=sp; slotIcons[i].enabled=sp; }
            }
            counter.RefreshUI(this);
            tablet.RefreshUI(this);
            foreach(var entry in controls)
            {
                bool show=visible.Contains(entry.Key);
                if(entry.Value.activeSelf!=show) entry.Value.SetActive(show);
            }
            clicked=null;
        }
    }
}
