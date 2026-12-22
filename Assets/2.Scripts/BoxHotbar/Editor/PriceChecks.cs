using UnityEditor;
using UnityEngine;
namespace Oisiku.Boxes
{
    public static class PriceChecks
    {
        static void Verify(bool ok,string name)
        {
            if(!ok) throw new System.Exception("가격 검사 실패  "+name);
        }
        [MenuItem("Tools/Oisiku/Check Pricing")]
        static void Run()
        {
            var root=new GameObject("Temporary price checks");
            try
            {
                var prices=root.AddComponent<StorePricing>();
                var s=root.AddComponent<DisplaySlot>();s.pricing=prices;
                var d=root.AddComponent<DayManager>();d.Begin();
                var b=root.AddComponent<CarryBox>();
                b.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,8);
                for(int i=0;i<8;i++) Verify(s.MoveOne(b,false),"진열");
                var first=s.Reserve(4);
                Verify(!prices.SetPrice("white",BoxGrade.F,150) && !prices.SetPrice("white",BoxGrade.B,167),"가격 제한");
                Verify(prices.SetPrice("white",BoxGrade.B,260) && s.Price==260,"가격 적용");
                Verify(prices.GetPrice("white",BoxGrade.S)==225 && prices.GetPrice("berry",BoxGrade.B)==165,"상품 및 등급 분리");
                var next=s.Reserve(4);
                Verify(first.total==660 && first.Change==340 && next.total==1040 && next.Change==960,"가격 고정");
                first.Present();next.Present();
                for(int i=0;i<4;i++) Verify(first.PackOne() && next.PackOne(),"포장");
                Verify(d.Pay(first,340) && !d.Pay(next,340) && d.Pay(next,960) && d.Revenue==1700,"결제");
                for(int p=30;p<=450;p+=5)
                {
                    int sum=p*4,change=((sum+999)/1000)*1000-sum;
                    Verify(change>=0 && change<1000 && change%10==0,"거스름돈 단위");
                    if(p>30) Verify(prices.Chance(p,BoxGrade.B)<=prices.Chance(p-5,BoxGrade.B),"구매 확률");
                }
                Verify(prices.Chance(450,BoxGrade.B)==0 && prices.Chance(30,BoxGrade.B)==1,"확률 범위");
                Debug.Log("가격·구매 확률·포장·결제 검사 통과");
            }
            finally {Object.DestroyImmediate(root);}
        }
    }
}
