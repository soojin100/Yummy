using System.Collections.Generic;
using UnityEngine;

namespace Oisiku.Boxes
{
    [DisallowMultipleComponent]
    public sealed class StorePricing : MonoBehaviour
    {
        internal RainbowBridge.SeolgiCooking cooking;
        public const int MinPrice=30, MaxPrice=450;
        [Range(0f,1f)] public float baseChance=.8f;
        [Min(0)] public float premiumPenalty=1.05f;
        [Min(0)] public float discountBonus=.8f;
        [Range(1f,2f)] public float weekendFactor=1.15f;
        public bool adjustTraffic=true;
        readonly Dictionary<string,int[]> overrides=new Dictionary<string,int[]>();
        readonly Dictionary<string,string> products=new Dictionary<string,string>();
        readonly Dictionary<string,RainbowBridge.RiceCakeTable.Row> recipes=new();
        internal void RegisterRecipe(string id,RainbowBridge.RiceCakeTable.Row recipe)
        {
            recipes[id]=recipe;
            Register(id,recipe.Name);
        }
        internal RainbowBridge.RiceCakeTable.Row Recipe(string id)=>
            id!=null && recipes.TryGetValue(id,out var recipe)?recipe:null;
        internal int Standard(string id,BoxGrade grade)
        {
            var recipe=Recipe(id);
            if(recipe==null || grade==BoxGrade.F) return Recommended(grade);
            if(recipe.GradeBonus>0) return recipe.PriceForGrade((int)grade);
            float gradeRatio=(float)Recommended(grade)/Recommended(BoxGrade.C);
            return Mathf.RoundToInt(recipe.BasePrice*gradeRatio/10f)*10;
        }
        internal int UnitCost(string id,int fallback)
        {
            var recipe=Recipe(id);
            return recipe==null?fallback:(int)decimal.Round(recipe.PieceCost,0,System.MidpointRounding.AwayFromZero);
        }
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
            int recommended=Standard(id,g);
            if(recommended==0 || string.IsNullOrEmpty(id) || !overrides.TryGetValue(id,out var a)) return recommended;
            return a[(int)g]>0?a[(int)g]:recommended;
        }
        public bool SetPrice(string id,BoxGrade g,int price)
        {
            if(string.IsNullOrWhiteSpace(id) || Recommended(g)==0 ||
               price<MinPrice || price>(Recipe(id)==null?MaxPrice:15000) || price%5!=0) return false;
            if(!overrides.TryGetValue(id,out var a)) overrides[id]=a=new int[5];
            a[(int)g]=price;
            return true;
        }
        public float Chance(int price,BoxGrade grade,float sensitivity=1,string id=null)
        {
            int standard=Standard(id,grade);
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
                value+=(float)s.Price/Standard(s.ItemId,s.Grade);
                count++;
            }
            float avg=count==0?1:value/count;
            float rep=Mathf.Clamp(1+day.Reputation*.001f,.7f,1.35f);
            float weekday=(day.Day-1)%7>=5?weekendFactor:1f;
            return Mathf.Clamp(rep*weekday*Mathf.Clamp(2-avg,.5f,1.25f),.5f,1.75f);
        }
    }
}
