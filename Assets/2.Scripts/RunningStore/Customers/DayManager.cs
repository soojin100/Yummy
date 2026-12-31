using UnityEngine;

namespace Oisiku.Boxes
{
    public enum DayPhase { Preparation, Open, Closing, Report }

    public sealed class DayManager : MonoBehaviour
    {
        [Min(1)] public float secondsPerDay=540;
        [Min(0)] public int startingCash=50000, pieceCost=70, dailyWages=0;
        public int Day {get;private set;}=1;
        public DayPhase Phase {get;private set;}
        public float Elapsed {get;private set;}
        public int Visits {get;private set;}
        public int PriceExits {get;private set;}
        internal void RecordPriceExit(){PriceExits++;}
        public int Sales {get;private set;}
        public int Pieces {get;private set;}
        public long Revenue {get;private set;}
        decimal soldCost;
        public long SoldCost=>(long)decimal.Round(soldCost,0,System.MidpointRounding.AwayFromZero);
        public long Wages {get;private set;}
        public int Reputation {get;private set;}
        public int TodayPoints {get;private set;}
        public int IngredientWaste {get;private set;}
        int priorIngredients;
        public int Discarded {get;private set;}
        public long WasteCost {get;private set;}
        public long Profit=>Revenue-SoldCost-Wages-WasteCost-Hiring;
        public long Purchases {get;private set;}
        public long Investment {get;private set;}
        public long Hiring {get;private set;}
        public int StaffWages {get;internal set;}
        public int LifetimePieces {get;private set;}
        public long CashFlow=>Revenue-Purchases-Wages-Investment-Hiring;
        public bool Spend(int cost,bool hiring=false)
        {
            if(cost<0 || Balance<cost || (Phase!=DayPhase.Preparation && Phase!=DayPhase.Open)) return false;
            if(hiring) Hiring+=cost; else Investment+=cost;
            return true;
        }
        public long Balance=>startingCash+previousCash+CashFlow;
        internal bool PayCart(long ingredients,long furniture)
        {
            if(ingredients<0 || furniture<0 || ingredients+furniture<=0 || ingredients+furniture>Balance ||
               (Phase!=DayPhase.Preparation && Phase!=DayPhase.Open)) return false;
            Purchases+=ingredients;
            Investment+=furniture;
            return true;
        }
        public bool Buy(int price)
        {
            if(price<=0 || price>Balance || Phase==DayPhase.Report || Phase==DayPhase.Closing) return false;
            Purchases+=price;return true;
        }
        long previousCash,baseLoss;
        int basePieces;
        public int Minute=>540+Mathf.Min(540,Mathf.FloorToInt(540f*Elapsed/Mathf.Max(1,secondsPerDay)));
        public string Clock=>$"{Minute/60:00}:{Minute%60:00}";
        public string Status=>Phase==DayPhase.Preparation?"준비 중":Phase==DayPhase.Open?"영업 중":
            Phase==DayPhase.Closing?"마감 중":"정산";
        public void Begin()
        {
            if(Phase==DayPhase.Preparation) Phase=DayPhase.Open;
        }
        public void Visit(){if(Phase==DayPhase.Open) Visits++;}
        public void Tick(float dt,int customers,long totalLoss,int totalDiscarded,int ingredients=0)
        {
            if(Phase==DayPhase.Report) return;
            IngredientWaste=Mathf.Max(0,ingredients-priorIngredients);
            WasteCost=System.Math.Max(0,totalLoss-baseLoss);
            Discarded=Mathf.Max(0,totalDiscarded-basePieces);
            if(Phase==DayPhase.Open)
            {
                float duration=Mathf.Max(1,secondsPerDay);
                Elapsed=Mathf.Min(duration,Elapsed+Mathf.Max(dt,0));
                if(Elapsed>=duration) Phase=DayPhase.Closing;
            }
            if(Phase==DayPhase.Closing && customers==0)
            {
                Wages=(long)dailyWages+StaffWages;
                Phase=DayPhase.Report;
            }
        }
        public bool Pay(DisplaySlot.Ticket ticket,int change)
        {
            if((Phase!=DayPhase.Open && Phase!=DayPhase.Closing) || ticket==null ||
                change!=ticket.Change || !ticket.Commit()) return false;
            Sales++; Pieces+=ticket.amount; LifetimePieces+=ticket.amount;
            Revenue+=ticket.total; soldCost+=ticket.amount*(ticket.pieceCost??pieceCost);
            int points=Mathf.Max(0,(int)ticket.grade-1)*ticket.amount;
            Reputation+=points;TodayPoints+=points;
            return true;
        }
        internal void RecordDisturbance()
        {
            int loss=Mathf.Min(5,Reputation);
            Reputation-=loss;
            TodayPoints-=loss;
        }
        public void NextDay()
        {
            if(Phase!=DayPhase.Report) return;
            priorIngredients+=IngredientWaste; IngredientWaste=0;previousCash+=CashFlow;Purchases=Investment=Hiring=0; baseLoss+=WasteCost; basePieces+=Discarded;
            Day++; Elapsed=0;PriceExits=Visits=Sales=Pieces=Discarded=TodayPoints=0;
            Revenue=WasteCost=Wages=0;soldCost=0;
            Phase=DayPhase.Preparation;
        }
    }
}
