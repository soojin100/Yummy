using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes
{
    // 추가: 과제D — 계산대 결제 완료 시 월드스페이스 플로팅 텍스트("+89,140원" 등, 위로 떠오르며 페이드아웃).
    // 기존 2D Payment 패널(BoxBarUI 등)은 그대로 두고, 이 연출만 신규로 가산한다.
    internal sealed class PaymentFloatText : MonoBehaviour
    {
        Text label;
        float elapsed;
        const float Duration=1.1f;
        const float RiseHeight=0.7f;

        internal static void Show(Vector3 worldPosition, long amount, Font font)
        {
            // 주의: GameObject의 Transform을 RectTransform으로 쓰려면 typeof(RectTransform)을
            // 생성 시점에 명시해야 한다(나중에 AddComponent<Canvas>만 해서는 교체되지 않음).
            var canvasGo=new GameObject("PaymentFloatText",typeof(RectTransform));
            canvasGo.transform.position=worldPosition;
            var canvas=canvasGo.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            var rootRt=(RectTransform)canvasGo.transform;
            rootRt.sizeDelta=new Vector2(4f,1f);
            canvasGo.transform.localScale=Vector3.one*0.01f;

            var textGo=new GameObject("Text",typeof(RectTransform));
            textGo.transform.SetParent(canvasGo.transform,false);
            var text=textGo.AddComponent<Text>();
            text.font=font?font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=52;
            text.fontStyle=FontStyle.Bold;
            text.alignment=TextAnchor.MiddleCenter;
            text.color=new Color(1f,0.87f,0.32f,1f);
            text.text=(amount>=0?"+":"")+amount.ToString("N0")+"원";
            var trt=text.rectTransform;
            trt.anchorMin=Vector2.zero;trt.anchorMax=Vector2.one;
            trt.offsetMin=Vector2.zero;trt.offsetMax=Vector2.zero;

            var outline=textGo.AddComponent<Outline>();
            outline.effectColor=new Color(0,0,0,0.85f);
            outline.effectDistance=new Vector2(1.5f,-1.5f);

            var anim=canvasGo.AddComponent<PaymentFloatText>();
            anim.label=text;
        }

        void Update()
        {
            elapsed+=Time.deltaTime;
            float p=Mathf.Clamp01(elapsed/Duration);
            transform.position+=Vector3.up*(RiseHeight*Time.deltaTime/Duration);
            var cam=Camera.main;
            if(cam) transform.rotation=cam.transform.rotation;
            if(label)
            {
                var c=label.color;
                c.a=1f-p;
                label.color=c;
            }
            if(p>=1f) Destroy(gameObject);
        }
    }
}
