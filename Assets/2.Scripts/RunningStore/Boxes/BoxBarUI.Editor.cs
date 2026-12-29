using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes
{
    public sealed partial class BoxBarUI
    {
#if UNITY_EDITOR
        // 편집모드 전용: Start의 런타임 HUD 생성을 지금(에디터에서) 실행해 Shop Canvas에 실제 자식으로 구워 넣는다.
        // 이렇게 저장하면 편집모드 하이어라키 = Play 결과(= "디버깅하면 UI가 달라짐" 해소).
        public void EditorAuthorHud()
        {
            bag = GetComponent<FiveBoxInventory>();
            counter = FindFirstObjectByType<TakeoutCounter>();
            if(!canvas || !counter){ Debug.LogError("[BoxBarUI] canvas/counter 없음 — HUD 작성 불가"); return; }
            EditorClearHud();
            panels.Clear(); labels.Clear(); controls.Clear();
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true)) panels[t.name]=t.gameObject;
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
                if(!IsUnderYummy(text.transform)) labels[text.name]=text;
            BuildSlotIcons();
            BuildTopHud();
        }
        void EditorClearHud()
        {
            foreach(var n in new[]{"Yummy Currency","Yummy Dishes","Yummy Steps","Yummy Tip"})
            {
                var tr = canvas.transform.Find(n);
                if(tr) DestroyImmediate(tr.gameObject);
            }
            // 옛 텍스트 바/힌트 제거(병합 잔재): 돈→우상단 칩, 포장진행→주문 티켓 배지, 하단 힌트바 삭제.
            foreach(var n in new[]{"Status Panel","Packing Panel","Hint Panel"})
            {
                var tr = FindDeep(canvas.transform, n); // 중첩(예: Hint Panel은 Inventory 밑)도 찾기
                if(tr) DestroyImmediate(tr.gameObject);
            }
            foreach(var img in canvas.GetComponentsInChildren<Image>(true))
                if(img && img.name.StartsWith("SlotIcon")) DestroyImmediate(img.gameObject);
        }
        static Transform FindDeep(Transform root, string name)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(t && t.name==name) return t;
            return null;
        }
#endif
    }
}
