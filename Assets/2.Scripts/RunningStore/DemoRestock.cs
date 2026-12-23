using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Oisiku.Boxes
{
    // 요리 연동 전 테스트용. 기존 상자를 재사용한다.
    public sealed class DemoRestock : MonoBehaviour
    {
        public DayManager day;
        void Update()
        {
            if(!day || day.Phase!=DayPhase.Preparation) return;
#if ENABLE_INPUT_SYSTEM
            if(Keyboard.current==null || !Keyboard.current.f1Key.wasPressedThisFrame) return;
#else
            if(!Input.GetKeyDown(KeyCode.F1)) return;
#endif
            var bag=GetComponent<FiveBoxInventory>();
            if(!bag || !bag.Held || GetComponent<BoxInput>().blocked) return;
            if(bag.Held.Quantity!=0 && (bag.Held.itemId!="seolgi_kit" || bag.Held.Quantity!=1)) return;
            bag.Held.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,24);
        }
    }
}
