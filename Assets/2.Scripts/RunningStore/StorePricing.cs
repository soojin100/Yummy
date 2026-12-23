using System.Collections.Generic;
using UnityEngine;

namespace Oisiku.Boxes
{
    [DisallowMultipleComponent]
    public sealed class StorePricing : MonoBehaviour
    {
        public const int MinPrice=30, MaxPrice=450;
        [Range(0f,1f)] public float baseChance=.8f;
        [Min(0)] public float premiumPenalty=1.05f;
        [Min(0)] public float discountBonus=.8f;
        [Range(1f,2f)] public float weekendFactor=1.15f;
        public bool adjustTraffic=true;
        readonly Dictionary<string,int[]> overrides=new Dictionary<string,int[]>();
        readonly Dictionary<string,string> products=new Dictionary<string,string>();
        public IEnumerable<string> Ids=>products.Keys;
        public string Title(string id)=>products.TryGetValue(id,out var name)?name:id;
        public void Register(string id,string title)
        {
            if(!string.IsNullOrWhiteSpace(id)) products[id]=string.IsNullOrWhiteSpace(title)?id:title;
        }
        public void Discover(Transform root)
        {
            foreach(var b in FindObjectsByType<CarryBox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if(b.gameObject.scene==gameObject.scene && b.kind==BoxKind.Food && !b.Disposed)
                    Register(b.itemId,b.itemName);
            if(!root) return;
            foreach(var s in root.GetComponentsInChildren<DisplaySlot>(true))
            {
                s.pricing=this;
                Register(s.ItemId,s.ProductName);
            }
        }
        public static int Recommended(BoxGrade g)=>g==BoxGrade.S?225:g==BoxGrade.A?195:
            g==BoxGrade.B?165:g==BoxGrade.C?150:0;
        public int GetPrice(string id,BoxGrade g)
        {
            int recommended=Recommended(g);
            if(recommended==0 || string.IsNullOrEmpty(id) || !overrides.TryGetValue(id,out var a)) return recommended;
            return a[(int)g]>0?a[(int)g]:recommended;
        }
        public bool SetPrice(string id,BoxGrade g,int price)
        {
            if(string.IsNullOrWhiteSpace(id) || Recommended(g)==0 ||
               price<MinPrice || price>MaxPrice || price%5!=0) return false;
            if(!overrides.TryGetValue(id,out var a)) overrides[id]=a=new int[5];
            a[(int)g]=price;
            return true;
        }
        public float Chance(int price,BoxGrade grade,float sensitivity=1)
        {
            int standard=Recommended(grade);
            if(standard==0 || price<=0) return 0;
            float delta=(float)price/standard-1;
            return Mathf.Clamp01(baseChance-delta*(delta>0?premiumPenalty:discountBonus)*sensitivity);
        }
        public float Traffic(Transform root,DayManager day)
        {
            if(!adjustTraffic || !root) return 1;
            float value=0;int count=0;
            foreach(var s in root.GetComponentsInChildren<DisplaySlot>())
            {
                s.pricing=this;
                if(!s.isActiveAndEnabled || s.Available<4 || Recommended(s.Grade)==0) continue;
                value+=(float)s.Price/Recommended(s.Grade);
                count++;
            }
            float avg=count==0?1:value/count;
            float rep=Mathf.Clamp(1+day.Reputation*.001f,.7f,1.35f);
            float weekday=(day.Day-1)%7>=5?weekendFactor:1f;
            return Mathf.Clamp(rep*weekday*Mathf.Clamp(2-avg,.5f,1.25f),.5f,1.75f);
        }
    }
}
