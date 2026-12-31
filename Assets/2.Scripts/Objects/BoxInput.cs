using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Oisiku.Boxes.Legacy
{
    [RequireComponent(typeof(FiveBoxInventory))]
    public sealed class BoxInput : MonoBehaviour
    {
        public Camera view;
        public LayerMask targetMask=~0;
        [Min(.1f)] public float distance=3;
        [Min(.03f)] public float pieceSeconds=.12f;
        [Min(.2f)] public float discardSeconds=.8f;
        public bool readE=true;
        public bool blocked,atCounter;
        [System.NonSerialized] public int skipClickFrame=-1;
        public string Prompt {get;private set;}
        public string Message=>Time.unscaledTime<until?message:"";
        string message;
        float until,elapsed;
        FiveBoxInventory bag;
        CarryBox box,source;
        BoxStand stand;
        DisplaySlot slot;
        WasteBin bin;
        TakeoutCounter counter;
        Component active;
        bool recover;

        void Awake()
        {
            bag=GetComponent<FiveBoxInventory>();
            if(!view) view=GetComponentInChildren<Camera>();
            if(!view) view=Camera.main;
        }
        void StopHold(){active=null;source=null;elapsed=0;}
        void OnDisable()=>StopHold();
        void OnApplicationFocus(bool focus){if(!focus) StopHold();}
        void Say(string text){message=text;until=Time.unscaledTime+1.1f;}

        void Update()
        {
            if(blocked || atCounter || Time.timeScale==0){StopHold();Prompt="";return;}
            int key=-1;
            bool left,right,leftDown,rightDown,eDown,eHeld,drop,launch;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            var m=Mouse.current;
            if(k==null || m==null){StopHold();return;}
            if(k.digit1Key.wasPressedThisFrame) key=0;
            if(k.digit2Key.wasPressedThisFrame) key=1;
            if(k.digit3Key.wasPressedThisFrame) key=2;
            if(k.digit4Key.wasPressedThisFrame) key=3;
            if(k.digit5Key.wasPressedThisFrame) key=4;
            left=m.leftButton.isPressed;right=m.rightButton.isPressed;
            leftDown=m.leftButton.wasPressedThisFrame;rightDown=m.rightButton.wasPressedThisFrame;
            eDown=k.eKey.wasPressedThisFrame;eHeld=k.eKey.isPressed;
            drop=k.gKey.wasPressedThisFrame;launch=k.rKey.wasPressedThisFrame;
#else
            for(int i=0;i<5;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) key=i;
            left=Input.GetMouseButton(0);right=Input.GetMouseButton(1);
            leftDown=Input.GetMouseButtonDown(0);rightDown=Input.GetMouseButtonDown(1);
            eDown=Input.GetKeyDown(KeyCode.E);eHeld=Input.GetKey(KeyCode.E);
            drop=Input.GetKeyDown(KeyCode.G);launch=Input.GetKeyDown(KeyCode.R);
#endif
            if(key>=0){StopHold();bag.Select(key);until=0;}
            Scan();
            if(drop || launch)
            {
                StopHold();
                if(!bag.Held) Say("들고 있는 상자가 없습니다");
                else if(!bag.TryRelease(view,launch)) Say("앞쪽 공간을 확보하세요");
                else Say(launch?"상자를 던졌습니다":"상자를 내려놓았습니다");
                return;
            }
            if(left && right){StopHold();return;}
            if((leftDown || rightDown) && Time.frameCount!=skipClickFrame)
            {
                StopHold();until=0;
                if(slot)
                {
                    recover=rightDown;
                    var error=slot.Error(bag.Held,recover);
                    if(error!=null) Say(error);
                    else {active=slot;source=bag.Held;}
                }
                else if(leftDown && box)
                    Say(!bag.handPoint?"Hand Point 연결 필요":bag.TryPickUp(box)?
                        (bag.Selected+1)+"번 칸에 보관":"빈칸이 없습니다");
                else if(leftDown && stand && bag.Held)
                    Say(bag.TryPlace(stand)?"거치대에 놓았습니다":"거치대를 확인하세요");
            }
            if(readE && eDown) Interact();
            if(active is DisplaySlot) Advance(recover?right:left);
            else if(readE) TickHold(eHeld);
        }

        // 기존 E 호출부는 계산과 폐기만 담당한다.
        public bool Interact()
        {
            if(blocked || atCounter) return false;
            Scan();
            if(counter){StopHold();counter.Use(this);return true;}
            if(!bin) return false;
            StopHold();until=0;
            if(bin.Accepts(bag.Held)){active=bin;source=bag.Held;}
            return true;
        }
        public void TickHold(bool down)
        {
            if(!(active is WasteBin)) return;
            Scan();Advance(down);
        }
        void Advance(bool down)
        {
            if(!down || blocked || !active || !source || source!=bag.Held ||
                (active!=slot && active!=bin)){StopHold();return;}
            elapsed+=Time.deltaTime;
            if(bin)
            {
                float duration=Mathf.Max(.2f,discardSeconds);
                Prompt="상자째 폐기   "+source.Label+"   "+Mathf.Min(100,(int)(100*elapsed/duration))+"%";
                if(elapsed<duration) return;
                Say(bin.Discard(source)?"상자를 폐기했습니다":"폐기할 수 없습니다");
                StopHold();return;
            }
            float step=Mathf.Max(.03f,pieceSeconds);
            while(elapsed>=step)
            {
                elapsed-=step;
                if(!slot.MoveOne(source,recover)){StopHold();break;}
            }
        }
        void Scan()
        {
            Prompt="";box=null;stand=null;slot=null;bin=null;counter=null;
            if(!view || !Physics.Raycast(view.transform.position,view.transform.forward,
                out var hit,distance,targetMask,QueryTriggerInteraction.Ignore)) return;
            var c=hit.collider;
            box=c.GetComponentInParent<CarryBox>();
            if(box){Prompt="좌클릭   "+box.Label+"  가져오기";return;}
            slot=c.GetComponentInParent<DisplaySlot>();
            bin=c.GetComponentInParent<WasteBin>();
            counter=c.GetComponentInParent<TakeoutCounter>();
            stand=c.GetComponentInParent<BoxStand>();
            if(slot) Prompt=slot.Label+"   좌클릭 꾹  진열   우클릭 꾹  회수";
            else if(bin) Prompt=bin.Accepts(bag.Held)?"E 꾹   "+bag.Held.Label+"  상자째 폐기":"빈 상자 또는 떡 상자 전용";
            else if(counter) Prompt=counter.Hint;
            else if(stand)
            {
                box=stand.Occupant;
                if(box) Prompt="좌클릭   "+box.Label+"  가져오기";
                else if(bag.Held) Prompt="좌클릭   거치대에 놓기";
            }
        }
    }
}
