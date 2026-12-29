using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes
{
    public sealed partial class BoxBarUI
    {
        // 칩에 생기: 코인 미세 흔들림(항상) + 금액 변동 시 톡 튀는 팝.
        void AnimateCurrency()
        {
            float dt = Time.unscaledDeltaTime;
            if(currencyChip)
            {
                curPunch = Mathf.MoveTowards(curPunch, 0f, dt*3f);
                float s = 1f + 0.12f*curPunch*curPunch;
                currencyChip.localScale = new Vector3(s, s, 1f);
            }
            if(coinRt)
            {
                coinPhase += dt*2.2f;
                coinRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(coinPhase)*8f);
                coinRt.localScale = Vector3.one*(1f + 0.05f*Mathf.Sin(coinPhase*1.3f));
            }
        }

        // 상호작용 키 아이콘을 대상(조준 지점) 바로 위에 띄운다. 키보드=키캡, 마우스=마우스 아이콘.
        void UpdateKeyHint()
        {
            if(!keyHintGo) return;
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
                if(keyHintCap){ keyHintCap.sprite = RoundedSprite(); keyHintCap.type = Image.Type.Sliced; keyHintCap.enabled=true; }
                if(keyHintLabel){ keyHintLabel.enabled=true; keyHintLabel.text=k; }
            }
            if(!keyHintGo.activeSelf) keyHintGo.SetActive(true);
        }
    }
}
