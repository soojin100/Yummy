using UnityEngine;

namespace Oisiku.Boxes
{
    // 추가: 과제E — 바닥 쓰레기(Mess)의 "청소 필요"/"청소 중" 상태를 보여주는 월드스페이스 빌보드 아이콘.
    // 주의: 프로젝트에 청소 관련 스프라이트 에셋이 없어(Resources/TabletArt/RiceShopToon 전수 확인됨)
    // 단색 Quad(플레이스홀더)로 구현한다. 추후 전용 스프라이트로 교체 필요.
    internal sealed class MessIconIndicator : MonoBehaviour
    {
        internal ShopStaff.Mess mess;
        MeshRenderer meshRenderer;
        MaterialPropertyBlock block;
        static readonly Color NeedsCleaning=new Color(1f,.55f,.12f,0.95f); // 주황 — 청소 필요(플레이스홀더)
        static readonly Color BeingCleaned=new Color(.25f,.75f,1f,0.95f); // 하늘색 — 청소 중(플레이스홀더)
        bool lastState;
        bool initialized;
        static Material sharedIconMaterial;

        void Awake()
        {
            meshRenderer=GetComponent<MeshRenderer>();
            block=new MaterialPropertyBlock();
        }

        // 과제4: CreatePrimitive 기본 머티리얼은 URP 미지원이라 마젠타로 보일 수 있음 — URP Unlit으로 직접 생성해 캐시.
        static Material GetOrCreateIconMaterial()
        {
            if(sharedIconMaterial) return sharedIconMaterial;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader) shader=Shader.Find("Unlit/Color");
            if(!shader) shader=Shader.Find("Sprites/Default");
            sharedIconMaterial=new Material(shader){name="MessIcon_URPUnlit (런타임 생성)"};
            return sharedIconMaterial;
        }

        void LateUpdate()
        {
            if(mess==null || mess.model==null){Destroy(gameObject);return;}
            bool cleaning=mess.cleaner!=null;
            if(!initialized || cleaning!=lastState)
            {
                initialized=true;lastState=cleaning;
                var color=cleaning?BeingCleaned:NeedsCleaning;
                block.SetColor("_Color",color);
                block.SetColor("_BaseColor",color);
                if(meshRenderer) meshRenderer.SetPropertyBlock(block);
            }
            var cam=Camera.main;
            if(cam) transform.rotation=cam.transform.rotation;
        }

        internal static MessIconIndicator Create(Transform model, ShopStaff.Mess mess)
        {
            var iconObj=GameObject.CreatePrimitive(PrimitiveType.Quad);
            iconObj.name="MessIcon (임시 비주얼 — 추후 전용 스프라이트로 교체 필요)";
            var collider=iconObj.GetComponent<Collider>();
            if(collider) Object.Destroy(collider);
            iconObj.transform.SetParent(model,false);
            iconObj.transform.localPosition=new Vector3(0,.55f,0);
            iconObj.transform.localScale=new Vector3(.22f,.22f,.22f);
            var renderer=iconObj.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.material=GetOrCreateIconMaterial();
            var indicator=iconObj.AddComponent<MessIconIndicator>();
            indicator.mess=mess;
            return indicator;
        }
    }
}
