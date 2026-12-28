using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
        }
        internal void Label(string key,string value)
        {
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
            if(panels[key].activeSelf!=show) panels[key].SetActive(show);
        }
        void LateUpdate()
        {
            visible.Clear();
            Panel("Inventory",!input.blocked || layout.Carrying);
            Label("Aim","+");
            string hint=layout.Carrying?layout.Hint:string.IsNullOrEmpty(input.Message)?input.Prompt:input.Message;
            if(counter.kitchen && !input.blocked)
                hint=counter.kitchen.Guide+(string.IsNullOrEmpty(hint)?"":"\n"+hint);
            Panel("Hint Panel",!string.IsNullOrEmpty(hint));
            Label("Hint",hint);
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                var item=bag.At(i);
                Panel("Highlight"+i,bag.Selected==i);
                Label("Item"+i,(i+1)+(bag.Selected==i?"   선택":"")+"\n"+
                    (item?item.Label:bag.furniture[i]?.label??"빈칸"));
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
