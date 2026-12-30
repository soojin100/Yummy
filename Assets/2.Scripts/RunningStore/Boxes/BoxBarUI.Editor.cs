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
            if(!canvas || !counter){ Debug.LogError("[BoxBarUI] canvas/counter 없음 — 프리팹 바인딩 불가"); return; }
            panels.Clear(); labels.Clear(); controls.Clear();
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true))
                if(!panels.ContainsKey(t.name)) panels.Add(t.name,t.gameObject);
            foreach(var text in canvas.GetComponentsInChildren<Text>(true))
                if(!IsUnderYummy(text.transform) && !labels.ContainsKey(text.name)) labels.Add(text.name,text);
            if(!BindSlotIcons())
                Debug.LogError("[BoxBarUI] Inventory.prefab 슬롯 프리팹 바인딩 실패. 슬롯을 코드로 만들지 않습니다.");
            else
                Debug.Log("[BoxBarUI] Inventory.prefab의 슬롯 프리팹 5개를 바인딩했습니다.");
        }
#endif
    }
}
