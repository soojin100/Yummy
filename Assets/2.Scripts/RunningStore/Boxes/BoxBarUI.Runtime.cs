using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes
{
    public sealed partial class BoxBarUI
    {
        // 재화 칩은 고정 HUD다. 디버그/초점 이동 때마다 커졌다 작아지는 연출은 제거한다.
        void AnimateCurrency()
        {
            if(currencyChip)
                currencyChip.localScale = Vector3.one;
            if(coinRt)
            {
                coinRt.localRotation = Quaternion.identity;
                coinRt.localScale = Vector3.one;
            }
        }

        // 상호작용 키 아이콘을 대상(조준 지점) 바로 위에 띄운다. 키보드=키캡, 마우스=마우스 아이콘.
        void UpdateKeyHint()
        {
            // 키는 대상 위에 떠 있는 단독 아이콘으로 표시하지 않는다.
            // 대상명·행동·키는 중앙 하단의 Focus 카드에서 함께 보여 준다.
            if(keyHintGo && keyHintGo.activeSelf) keyHintGo.SetActive(false);
            return;
            /*
            var cam = input ? input.view : null;
            if(!cam || input==null || !input.HasHint){ if(keyHintGo.activeSelf) keyHintGo.SetActive(false); return; }
            var sp = cam.WorldToScreenPoint(input.HintPoint);
            if(sp.z <= 0f){ if(keyHintGo.activeSelf) keyHintGo.SetActive(false); return; }
            var parent = (RectTransform)keyHintRt.parent;
            var eventCamera = canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, eventCamera, out var point);
            point.y += 64f; // --space-16 in Canvas units: consistent clearance at different resolutions.
            var half = keyHintRt.sizeDelta * .5f;
            point.x = Mathf.Clamp(point.x, parent.rect.xMin+half.x+12, parent.rect.xMax-half.x-12);
            point.y = Mathf.Clamp(point.y, parent.rect.yMin+half.y+12, parent.rect.yMax-half.y-12);
            keyHintRt.localPosition = new Vector3(point.x,point.y,0f);
            string k = input.HintKey;
            bool mouse = (k=="LMB" || k=="RMB");
            if(mouse)
            {
                if(keyHintCap) keyHintCap.enabled=false;
                if(keyHintLabel) keyHintLabel.enabled=false;
                if(keyHintMouse){ keyHintMouse.sprite = MouseSprite(k=="RMB"); keyHintMouse.enabled=true; }
            }
            else
            {
                if(keyHintMouse) keyHintMouse.enabled=false;
                if(keyHintCap){ keyHintCap.sprite = RoundedSprite(); keyHintCap.type = Image.Type.Simple; keyHintCap.enabled=true; }
                if(keyHintLabel){ keyHintLabel.enabled=true; keyHintLabel.text=k; }
            }
            if(!keyHintGo.activeSelf) keyHintGo.SetActive(true);
            */
        }
    }
}
