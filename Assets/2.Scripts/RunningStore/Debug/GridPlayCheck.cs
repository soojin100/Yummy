#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections;

namespace Oisiku.Boxes
{
    public static class GridPlayCheck
    {
        [MenuItem("Tools/Oisiku/Check Grid Demo (Play Mode)")]
        static void Run()
        {
            var layout=Object.FindFirstObjectByType<ShopLayout>();
            if(!Application.isPlaying || !layout || !layout.gameObject.scene.IsValid() ||
                !layout.desk || !layout.desk.day || !layout.desk.GetComponent<SupplyPhone>() ||
                layout.desk.day.Day!=1 || layout.desk.day.Phase!=DayPhase.Preparation ||
                layout.desk.day.Balance!=50000 || layout.Carrying)
            { Debug.LogWarning("ShopLayout이 있는 새 매장에서 Play 직후 실행하세요.");return; }
            layout.StartCoroutine(Check(layout));
        }

        static void Require(bool result,string step)
        {
            if(!result) throw new System.Exception("매장 테스트 실패 · "+step);
        }
        static IEnumerator Check(ShopLayout layout)
        {
            yield return null;
            var d=layout.desk;
            var player=Object.FindFirstObjectByType<BoxInput>();
            var staff=d.GetComponent<ShopStaff>();
            var supply=d.GetComponent<SupplyPhone>();
            if (!player || !player.GetComponent<FiveBoxInventory>() || !staff || !supply ||
                !d.shelfRoot || !d.basketRack || !d.returns || !d.entrance || !d.customers || !d.pricing)
            {
                Debug.LogError("GridPlayCheck failed: store references are incomplete.");
                yield break;
            }
            supply.delay=.1f;
            layout.OrderFurniture(4);
            yield return new WaitForSeconds(.45f);
            var package=Object.FindFirstObjectByType<FurnitureParcel>();
            Require(package && package.kind==4 && d.Balance==46200,"배송 및 차감");
            layout.Receive(player,package);
            Require(package.Opened && !layout.Carrying,"상자 개봉");
            layout.Receive(player,package);
            Require(layout.Carrying && layout.Placing,"수령");
            layout.TestCancel();
            Require(layout.Carrying && !layout.Placing && !package.gameObject.activeSelf,"취소 후 손에 유지");
            layout.TestReturn();
            Require(package.gameObject.activeSelf && !layout.Carrying,"반납 복구");
            layout.Receive(player,package);
            Require(layout.TestBlocked(new Vector3(2.09f,0,-4.65f)),"의자 뒤 벽 접근 경고");
            layout.TestInstall(new Vector3(2.09f,0,-3.08f));
            var table=Object.FindFirstObjectByType<DiningTable>();
            Require(table && table.GetComponent<FurnitureCells>().area.center==new Vector3(2f,0,-3) && d.Balance==46200,"격자 및 재차감 방지");
            layout.Lift(player,table.transform);
            layout.SwitchSlot(1);
            Require(!layout.Carrying && !player.GetComponent<FiveBoxInventory>().Occupied,"빈손 전환");
            player.GetComponent<FiveBoxInventory>().Select(0);
            layout.Resume(player);
            layout.TestCancel();
            Require(layout.Carrying && !layout.Placing && !table.gameObject.activeSelf,"설치된 식탁 손에 유지");
            layout.TestReturn();
            Require(table.gameObject.activeSelf,"원위치");
            Require(staff.Hire() && staff.Assign(0,StaffRole.Cashier),"계산 배정");
            var slot=d.shelfRoot.GetComponentInChildren<DisplaySlot>();
            var box=new GameObject("검사용 상품").AddComponent<CarryBox>();
            box.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,4);
            for(int i=0;i<4;i++) Require(slot.MoveOne(box,false),"진열");
            Object.Destroy(box.gameObject);
            var inventory=player.GetComponent<FiveBoxInventory>();
            player.TakeOne(slot,null);
            var one=inventory.Held;
            Require(one && one.single && one.Quantity==1 && slot.Available==3,"떡 한 개 집기");
            inventory.Select(1);
            Require(!inventory.Occupied && !one.gameObject.activeSelf,"떡 보관");
            inventory.Select(0);
            Require(slot.MoveOne(one,false) && inventory.RemoveHeld(one),"떡 다시 진열");
            one.DisposeBox();
            int total=d.basketRack.GetComponentsInChildren<CarryBox>().Length;
            Require(total>0,"장바구니 비치");
            d.customers.diningChance=0;
            d.customers.dailyLimit=1;
            d.pricing.baseChance=1;
            d.Use(player);
            float until=Time.time+45;
            bool entered=false,walked=false;
            int packed=0;
            while(d.Sales==0 && Time.time<until)
            {
                if(d.returns.childCount==1)
                {
                    int remaining=0;
                    foreach(var piece in Object.FindObjectsByType<CheckoutPiece>(FindObjectsSortMode.None))
                        if(piece.GetComponent<Collider>().enabled) remaining++;
                    packed=4-remaining;
                }
                var worker=Object.FindFirstObjectByType<StoreWorker>();
                if(worker)
                {
                    float distance=Vector3.Distance(worker.transform.position,d.entrance.position);
                    if(distance<1) entered=true;
                    if(entered && distance>2 && distance<7) walked=true;
                }
                yield return null;
            }
            Require(entered && walked,"입구 출근과 계산대 이동");
            Require(packed==4,"개별 포장");
            var basket=d.returns.GetComponentInChildren<CarryBox>();
            Require(inventory.TryPickUp(basket) && inventory.Occupied,"장바구니 회수");
            inventory.Select(1);
            Require(!inventory.Occupied,"장바구니 보관");
            inventory.Select(0);
            Require(inventory.RemoveHeld(basket),"장바구니 꺼내기");
            d.ReturnBasket(basket,false);
            Require(d.basketRack.GetComponentsInChildren<CarryBox>().Length==total,"장바구니 수동 반납");
            Require(d.Sales==1 && d.Revenue==660 && slot.Reserved==0,"개별 포장 및 직원 결제");
            layout.Expand();
            Require(layout.Level==1 && d.day.Investment==12800,"영업 중 확장");
            Debug.Log("배송, 취소, 격자 설치, 직원 자동 결제, 확장 검사 통과. Play를 종료해 테스트 상태를 초기화하세요.");
        }
    }
}
#endif
