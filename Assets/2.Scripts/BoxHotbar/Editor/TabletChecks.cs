using UnityEngine;
using UnityEditor;

namespace Oisiku.Boxes
{
    public static class TabletChecks
    {
        static void Check(bool success,string name)
        {
            if(!success) throw new System.Exception("태블릿 검사 실패  "+name);
        }
        [MenuItem("Tools/Oisiku/Check Tablet")]
        static void Run()
        {
            var root=new GameObject("Temporary tablet checks");
            try
            {
                var desk=root.AddComponent<TakeoutCounter>();
                var staff=root.AddComponent<ShopStaff>();
                var day=root.AddComponent<DayManager>();
                desk.day=day;staff.desk=desk;
                Check(!day.Spend(50001) && day.Balance==50000,"잔액 부족");
                Check(day.Spend(2500) && day.Investment==2500 && day.Purchases==0,"가구 구매 분리");
                Check(day.Buy(1680) && day.Purchases==1680,"재료 발주");
                Check(staff.Hire() && staff.Hire() && day.Hiring==2400,"직원 채용");
                Check(staff.Assign(0,StaffRole.Cashier) && !staff.Assign(1,StaffRole.Cashier),"중복 배정");
                Check(staff.Assign(0,StaffRole.Stock) && staff.Assign(1,StaffRole.Cashier),"업무 변경");
                var child=new GameObject("Worker");
                child.transform.SetParent(root.transform);
                var worker=child.AddComponent<StoreWorker>();
                var stand=root.AddComponent<BoxStand>();
                stand.anchor=root.transform;
                var box=new GameObject("Food").AddComponent<CarryBox>();
                box.transform.SetParent(root.transform);
                Check(stand.TryPlace(box),"거치");
                worker.Init(staff,null,StaffRole.Stock,()=>{});
                var bag=child.GetComponent<FiveBoxInventory>();
                Check(bag.TryPickUp(box) && bag.TryPlace(stand) && stand.Occupant==box,"상자 반납");
                desk.first=child.transform;
                child.transform.localPosition=Vector3.left*1.2f;
                Check(Vector3.Distance(staff.RegisterPoint,Vector3.right*1.2f)<.001f,"캐셔 맞은편");
                day.Begin();
                Check(staff.Hire() && staff.StartDay(2)==2 && staff.Eligible==2 && day.Spend(1000),"영업 중 채용과 투자");
                Check(staff.Assign(2,StaffRole.Server),"출근 전 배정");
                day.Tick(540,0,0,0);day.Tick(540,0,0,0);
                Check(day.Wages==1300 && day.Balance==39920 && day.Profit==-4900,"정산");
                day.NextDay();
                Check(day.Balance==39920 && day.Hiring==0 && day.Investment==0 && staff.Count==3 && staff.Eligible==3,"이월");
                Debug.Log("태블릿 결제·배정·상자 반납·급여 검사 통과");
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
