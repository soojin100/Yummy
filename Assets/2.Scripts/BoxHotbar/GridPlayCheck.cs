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
            var layout=Object.FindObjectOfType<ShopLayout>();
            if(!Application.isPlaying || !layout || layout.gameObject.scene.name!="DisplayDemo" ||
                !layout.desk || layout.desk.day.Day!=1 || layout.desk.day.Phase!=DayPhase.Preparation ||
                layout.desk.day.Balance!=50000 || layout.Carrying)
            { Debug.LogWarning("새 DisplayDemo에서 Play 직후 실행하세요.");return; }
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
            var player=Object.FindObjectOfType<BoxInput>();
            var staff=d.GetComponent<ShopStaff>();
            var supply=d.GetComponent<SupplyPhone>();
            supply.delay=.1f;
            layout.OrderFurniture(4);
            yield return new WaitForSeconds(.45f);
            var package=Object.FindObjectOfType<FurnitureParcel>();
            Require(package && package.kind==4 && d.Balance==46200,"배송 및 차감");
            layout.Receive(player,package);
            Require(layout.Carrying,"수령");
            layout.TestCancel();
            Require(package.gameObject.activeSelf && !layout.Carrying,"취소 복구");
            layout.Receive(player,package);
            layout.TestInstall(new Vector3(2.09f,0,-2.44f));
            var table=Object.FindObjectOfType<DiningTable>();
            Require(table && table.transform.position==new Vector3(2,0,-2.5f) && d.Balance==46200,"격자 및 재차감 방지");
            Require(staff.Hire() && staff.Assign(0,StaffRole.Cashier),"계산 배정");
            var slot=d.shelfRoot.GetComponentInChildren<DisplaySlot>();
            var box=new GameObject("검사용 상품").AddComponent<CarryBox>();
            box.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,4);
            for(int i=0;i<4;i++) Require(slot.MoveOne(box,false),"진열");
            Object.Destroy(box.gameObject);
            d.customers.diningChance=0;
            d.customers.dailyLimit=1;
            d.pricing.baseChance=1;
            d.Use(player);
            float until=Time.time+45;
            while(d.Sales==0 && Time.time<until) yield return null;
            Require(d.Sales==1 && d.Revenue==660 && slot.Reserved==0,"직원 자동 포장 및 결제");
            layout.Expand();
            Require(layout.Level==1 && d.day.Investment==12800,"영업 중 확장");
            Debug.Log("배송, 취소, 격자 설치, 직원 자동 결제, 확장 검사 통과. Play를 종료해 테스트 상태를 초기화하세요.");
        }
    }
}
#endif
