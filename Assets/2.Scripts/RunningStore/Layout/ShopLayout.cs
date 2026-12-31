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
        public int[] expansionCosts={9000,16000};
        public int[] requiredPieces={4,48};
        public int[] requiredReputation={0,20};
        public int Level {get;private set;}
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
        readonly List<(Vector3 pos,string title)> alerts=new List<(Vector3 pos,string title)>();
        void Start()
        {
            // Environment 아래의 벽도 가구 배치 경계에 포함한다.
            foreach(var go in gameObject.scene.GetRootGameObjects())
            foreach(var wall in go.GetComponentsInChildren<BoxCollider>())
            {
                var t=wall.transform;
                if(t.parent && t.parent.name!="Environment") continue;
                if(wall.bounds.size.y>3f && (wall.bounds.size.x>=10f || wall.bounds.size.z>=10f))
                    roomWalls.Add(wall);
                if(!floor && t.position==new Vector3(0,-.1f,0)) floor=t;
                if(!backWall && t.position==new Vector3(0,1.6f,-5)) backWall=t;
                if(!leftWall && t.position==new Vector3(-6,1.6f,0)) leftWall=t;
                if(!rightWall && t.position==new Vector3(6,1.6f,0)) rightWall=t;
            }
        }
        public void Cancel(){selectedFixture=null;selectedAccess=null;kind=-1;moving=null;picked=false;heading=0;message="";}
        [Min(.1f)] public float gridSize=.5f;
        FurnitureParcel dock;
        bool unpacking;
        BoxInput carrier;
        GameObject parcel;
        FurniturePreview preview,inspection;
        bool pinned,hideDuringPlacement;
        float inspectionDepth;
        BoxInput observer;
        internal bool GridVisible=>carrier?(aiming?!hideDuringPlacement:pinned):pinned;
        Bounds FloorArea=>new Bounds(new Vector3(0,0,5-Depth*.5f),new Vector3(12,0,Depth));

        public bool Carrying=>carrier;
        int startFrame;
        
        float discardTime;
        void OnDisable(){if(carrier) EndCarry();inspection?.Dispose();inspection=null;}
        void Update()
        {
            Ship();
            if((carrier || inspection!=null) && accessRevision!=FurnitureAccess.Revision)
            {
                CollectAccess();
                dirtyPreview=true;
                nextPreview=nextObstacleScan=0;
            }
            if(!carrier){UpdateInspection();return;}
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
            if(MovingRegister && (cancel || restore || desk.InUse)){EndCarry();return;}
            if(!MovingRegister && slotIndex>=0){SwitchSlot(slotIndex);return;}
            var disposal=MovingRegister?null:TargetBin();
            if(disposal)
            {
                if(discard)
                {
                    discardTime+=Time.deltaTime;
                    if(discardTime>=carrier.discardSeconds) DiscardFurniture(disposal);
                    return;
                }
                discardTime=0;
                message="쓰레기통 · E를 길게 눌러 폐기";
                if(aiming){picked=false;ShowAccess(false);preview.HideModel(GridVisible);}
                if(!restore && !cancel) return;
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
                if(!pickedLast || target!=snapped || rotate)
                {
                    message="";dirtyPreview=true;
                    target=snapped;
                }
            }
            if(!picked)
            {
                if(Time.unscaledTime>=nextObstacleScan) CollectReservations(carrier);
                ShowAccess(false);preview.HideModel(GridVisible);return;
            }
            bool obscured=Physics.Raycast(ray,out var hit,range-.04f,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            bool fits=Valid(carrier);
            if(obscured) conflicts.Add(hit.collider.bounds);
            if(fits && !obscured && ((dirtyPreview && (Time.unscaledTime>=nextPreview || place)) || Time.unscaledTime>=nextPreview+.65f))
                RefreshRoutes();
            bool blocked=!fits || obscured || (!dirtyPreview && !routesOK);
            bool ok=!blocked && !dirtyPreview;
            ShowAccess(true);
            preview.Draw(ModelPosition,Rotation,Reservation,blocked,conflicts);
            message=!fits?(clearanceHint??"다른 가구, 사람 또는 입고 구역과 겹칩니다"):obscured?"시야가 막혀 있습니다":dirtyPreview?"동선 확인 중":routeHint;
            if(place && ok)
            {
                ShowOriginal(true);
                Physics.SyncTransforms();
                Install(carrier);
                if(carrier && moving) ShowOriginal(false);
            }
        }
    }
}
