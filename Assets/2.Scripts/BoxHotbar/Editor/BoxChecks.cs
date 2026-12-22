using UnityEngine;
using UnityEditor;
namespace Oisiku.Boxes
{
    public static class BoxChecks
    {
        static void Check(bool pass,string label)
        {
            if(!pass) throw new System.Exception("상자 테스트 실패 - "+label);
        }
        [MenuItem("Tools/Oisiku/Check Five Boxes")]
        static void Test()
        {
            var root=new GameObject("Temporary box checks");
            try
            {
                var bag=root.AddComponent<FiveBoxInventory>();
                bag.handPoint=root.transform;
                var boxes=new CarryBox[6];
                for(int i=0;i<6;i++)
                {
                    var obj=new GameObject("Box");
                    obj.transform.SetParent(root.transform);
                    boxes[i]=obj.AddComponent<CarryBox>();
                    if(i==1) Check(!bag.TryPickUp(boxes[i]) && !bag.At(1),"다른 빈칸 자동 사용 방지");
                    if(i<5) bag.Select(i);
                    Check(bag.TryPickUp(boxes[i])==(i<5),"용량");
                }
                Check(!boxes[5].Owner && boxes[5].gameObject.activeSelf,"초과 상자 보존");
                bag.Select(0);
                Check(bag.Held==boxes[0] && bag.Held.TryRemove(6),"첫 상자 차감");
                bag.Select(1);
                Check(bag.Held==boxes[1] && bag.Held.Quantity==24,"개별 수량");
                for(int i=0;i<5;i++) Check(boxes[i].gameObject.activeSelf==(i==1),"선택 표시");
                var stand=new GameObject("Stand").AddComponent<BoxStand>();
                stand.transform.SetParent(root.transform);
                stand.anchor=stand.transform;
                Check(bag.TryPlace(stand) && !bag.Held && stand.Occupant==boxes[1],"내려놓기");
                bag.Select(0);
                Check(!bag.TryPlace(stand) && bag.Held.Quantity==18,"덮어쓰기 방지");
                Check(!bag.TryPickUp(boxes[1]) && stand.Occupant==boxes[1],"거치대 보존");
                bag.Select(1);
                Check(bag.TryPickUp(boxes[1]) && bag.Selected==1 && !stand.Occupant,"재획득");
                Debug.Log("상자 인벤토리 검사 통과");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
