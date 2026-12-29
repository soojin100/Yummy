#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout : MonoBehaviour
    {
        public TakeoutCounter desk;
        public Transform floor,backWall,leftWall,rightWall;
        public int[] prices={2500,4500,6000,1200};
        public int[] expansionCosts={9000,16000};
        public int[] requiredPieces={4,48};
        public int[] requiredReputation={0,20};
        public int Level {get;private set;}
        int peak;
        int kind=-1,heading;
        Transform moving;
        Vector3 target;
        bool picked;
        string message="";
        bool aiming,dirtyPreview;
        public bool Placing=>carrier && aiming;
        float nextPreview;
        bool routesOK;
        string routeHint;
        GameObject zones;
        readonly List<GameObject> pads=new List<GameObject>();
        readonly List<(Vector3 pos,string title)> alerts=new List<(Vector3 pos,string title)>();
        readonly Dictionary<BoxStorage,DisplaySlot> templates=new Dictionary<BoxStorage,DisplaySlot>();
        void Start()
        {
            foreach(var shelf in desk.shelfRoot.GetComponentsInChildren<DisplaySlot>())
            {
                if(templates.ContainsKey(shelf.storage)) continue;
                var template=Instantiate(shelf,transform);
                template.gameObject.SetActive(false);
                templates.Add(shelf.storage,template);
            }
            // 이전 버전의 데모 씬은 기본 블록 위치로 참조를 찾는다.
            foreach(var go in gameObject.scene.GetRootGameObjects())
            {
                var t=go.transform;
                if(!go.GetComponent<BoxCollider>()) continue;
                if(!floor && t.position==new Vector3(0,-.1f,0)) floor=t;
                if(!backWall && t.position==new Vector3(0,1.6f,-5)) backWall=t;
                if(!leftWall && t.position==new Vector3(-6,1.6f,0)) leftWall=t;
                if(!rightWall && t.position==new Vector3(6,1.6f,0)) rightWall=t;
            }
        }
        public void Cancel(){kind=-1;moving=null;picked=false;heading=0;message="";}
        [Min(1)] public int diningPrice=3800;
        [Min(.1f)] public float gridSize=.5f;
        FurnitureParcel dock;
        bool unpacking;
        BoxInput carrier;
        GameObject parcel,preview,marker;
        public bool Carrying=>carrier;
        int startFrame;
        float discardTime;
        void OnDisable(){if(carrier) EndCarry();}
        void Update()
        {
            if(desk && desk.day) peak=Mathf.Max(peak,desk.Reputation);
            Ship();
            if(!carrier) return;
            if(!CanEdit || carrier.atCounter){EndCarry();return;}
            if(startFrame==Time.frameCount) return;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;var m=Mouse.current;
            if(k==null || m==null) return;
            int slotIndex=-1;
            for(int i=0;i<5;i++) if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) slotIndex=i;
            bool discard=k.eKey.isPressed;
            bool restore=k.qKey.wasPressedThisFrame;
            bool cancel=m.rightButton.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame;
            bool rotate=k.rKey.wasPressedThisFrame,place=m.leftButton.wasPressedThisFrame;
#else
            int slotIndex=-1;
            for(int i=0;i<5;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) slotIndex=i;
            bool discard=Input.GetKey(KeyCode.E);
            bool restore=Input.GetKeyDown(KeyCode.Q);
            bool cancel=Input.GetMouseButtonDown(1)||Input.GetKeyDown(KeyCode.Escape);
            bool rotate=Input.GetKeyDown(KeyCode.R),place=Input.GetMouseButtonDown(0);
#endif
            if(slotIndex>=0){SwitchSlot(slotIndex);return;}
            if(discard && Physics.Raycast(carrier.view.transform.position,carrier.view.transform.forward,
                out var binHit,carrier.distance,carrier.targetMask,QueryTriggerInteraction.Ignore)
                && binHit.collider.GetComponentInParent<WasteBin>())
            {
                discardTime+=Time.deltaTime;
                if(discardTime>=carrier.discardSeconds)
                {
                    if(moving)
                    {
                        var rack=moving.GetComponent<TrayRack>();
                        if(rack && rack.Loaded){message="쟁반을 먼저 꺼내세요";return;}
                        var shelf=moving.GetComponent<DisplaySlot>();
                        if(shelf && shelf.Count>0){message="진열대를 먼저 비워 주세요";return;}
                        Destroy(moving.gameObject);
                        moving=null;
                        desk.navigation.Rebuild();
                    }
                    else if(unpacking && dock)
                    {
                        Destroy(dock.gameObject);dock=null;unpacking=false;
                        desk.GetComponent<SupplyPhone>().dockReserved=false;
                    }
                    EndCarry();
                }
                return;
            }
            discardTime=0;
            if(restore){EndCarry();return;}
            if(cancel){if(aiming) TogglePlacement();return;}
            if(!aiming){if(place) TogglePlacement();return;}
            if(rotate) RotatePreview();
            var eye=carrier.view.transform;
            var ray=new Ray(eye.position,eye.forward);
            bool pickedLast=picked;
            picked=new Plane(Vector3.up,0).Raycast(ray,out float range) && range<5.5f;
            if(picked)
            {
                var snapped=RootAt(ray.GetPoint(range));
                if(!pickedLast || target!=snapped || rotate){message="";dirtyPreview=true;}
                target=snapped;
                if(Physics.Raycast(ray,out var hit,range-.04f,Physics.AllLayers,QueryTriggerInteraction.Ignore)) picked=false;
            }
            preview.SetActive(picked);marker.SetActive(picked);zones.SetActive(picked);
            if(!picked) return;
            preview.transform.SetPositionAndRotation(Center+Vector3.up*.025f,Rotation);
            marker.transform.position=target+Rotation*Vector3.forward*(kind==3 || IsRack(kind) ? .57f : -.56f)+Vector3.up*.085f;
            bool fits=Valid(carrier);
            if((dirtyPreview && (Time.unscaledTime>=nextPreview || place)) || Time.unscaledTime>=nextPreview+.65f)
                RefreshRoutes();
            zones.SetActive(!dirtyPreview);
            bool ok=fits && !dirtyPreview && routesOK;
            Paint(preview,dirtyPreview?Color.yellow:ok?Color.green:Color.red);
            message=dirtyPreview?"동선 확인 중":!routesOK?routeHint:!fits?"다른 가구, 사람 또는 입고 구역과 겹칩니다":routeHint;
            if(place && ok)
            {
                if(moving) moving.gameObject.SetActive(true);
                Physics.SyncTransforms();
                Install(carrier);
                if(carrier && moving) moving.gameObject.SetActive(false);
            }
        }
    }
}
