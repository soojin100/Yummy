using UnityEngine;
using UnityEditor;
namespace Oisiku.Boxes
{
    public static class DayChecks
    {
        static void Check(bool pass,string label)
        {
            if(!pass) throw new System.Exception("하루 진행 검사 실패  "+label);
        }
        [MenuItem("Tools/Oisiku/Check Day")]
        static void Run()
        {
            var go=new GameObject("Temporary day checks");
            try
            {
                var d=go.AddComponent<DayManager>();
                var s=go.AddComponent<DisplaySlot>();
                var b=go.AddComponent<CarryBox>();
                d.Tick(300,0,0,0);
                Check(d.Clock=="09:00" && d.Balance==50000,"준비");
                Check(!d.Buy(50001) && d.Buy(5040) && d.Balance==44960,"발주");
                d.Begin();
                d.Tick(180,0,0,0);
                Check(d.Clock=="12:00","시계");
                for(int i=0;i<18;i++)
                {
                    d.Visit();
                    b.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,4);
                    for(int j=0;j<4;j++) Check(s.MoveOne(b,false),"진열");
                    var t=s.Reserve(4);
                    t.Present();
                    for(int n=0;n<4;n++)
                    {
                        Check(!d.Pay(t,340),"미포장 결제 거절");
                        Check(t.PackOne(),"한 조각 담기");
                    }
                    if(i==17) d.Tick(360,1,0,0);
                    Check(!d.Pay(t,330) && d.Pay(t,340) && !d.Pay(t,340),"오결제 및 재결제");
                }
                Check(d.Phase==DayPhase.Closing && d.Clock=="18:00","마감 대기");
                d.Tick(2,0,0,0);
                Check(d.Phase==DayPhase.Report && d.Pieces==72 && d.Revenue==11880 &&
                      d.SoldCost==5040 && d.Profit==6840 && d.Reputation==72,"B급 정산");
                d.NextDay(); d.NextDay();
                Check(d.Day==2 && d.Balance==56840 && d.Revenue==0 && d.Reputation==72,"이월");
                d.dailyWages=1000;
                d.Begin();d.Tick(540,0,1680,24);d.Tick(540,0,1680,24);
                Check(d.Balance==55840 && d.Profit==-2680,"폐기 및 급여");
                d.NextDay();d.Tick(0,0,1680,24);
                Check(d.WasteCost==0 && d.Balance==55840,"폐기 중복 방지");
                d.Begin();
                b.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,4);
                for(int i=0;i<4;i++) Check(s.MoveOne(b,false),"매장 진열");
                var meal=s.Reserve(4);
                Check(!d.Pay(meal,340),"식사 전 결제 거부");
                meal.FinishMeal();
                Check(d.Pay(meal,340) && !d.Pay(meal,340) && meal.Packed==0,"매장 결제");
                Debug.Log("하루 진행 및 정산 검사 통과");
            }
            finally {Object.DestroyImmediate(go);}
        }
    }
}
