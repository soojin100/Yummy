using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RainbowBridge.ShopPlay
{
    [RequireComponent(typeof(CharacterController), typeof(StoreBag))]
    public sealed class ShopWalker : MonoBehaviour
    {
        public Camera eye;
        public ShopTill till;
        public float walk = 3.6f, sprint = 5.6f, sensitivity = .12f;
        [Min(.1f)] public float reach = 3f, holdTime = .35f;
        public LayerMask mask = ~0;
        public Font koreanFont;
        CharacterController body;
        StoreBag bag;
        ShopTarget target;
        float pitch, gravity, progress, expiry;
        bool opened, free, consumed;
        string notice;
        GUIStyle text;
        Vector2 scroll;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            bag = GetComponent<StoreBag>();
            if (!eye) eye = GetComponentInChildren<Camera>();
            if (!eye) { Debug.LogError("ShopWalker에 카메라를 연결하세요."); enabled = false; }
            if (!koreanFont) koreanFont = Font.CreateDynamicFontFromOSFont(
                new [] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 18);
        }
        void OnEnable() => Mode(false, false);
        void OnDisable() => Mode(false, true);
        void OnApplicationFocus(bool focus) { if (!focus && isActiveAndEnabled) Mode(false, true); }
        void Mode(bool inventory, bool unlock)
        {
            opened = inventory;
            free = unlock;
            Cursor.visible = unlock || inventory;
            Cursor.lockState = unlock || inventory ? CursorLockMode.None : CursorLockMode.Locked;
            target = null;
            progress = 0;
            consumed = false;
        }
        void Notify(string message) { notice = message; expiry = Time.time + 1.5f; }
        void Update()
        {
            Vector2 move, look;
            bool tab, escape, click, run, use, take;
            float wheel;
            int digit = -1;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null) return;
            move = new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
                               (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            look = m.delta.ReadValue();
            tab = k.tabKey.wasPressedThisFrame;
            escape = k.escapeKey.wasPressedThisFrame;
            click = m.leftButton.wasPressedThisFrame;
            run = k.leftShiftKey.isPressed;
            use = k.eKey.isPressed;
            take = k.rKey.wasPressedThisFrame;
            wheel = m.scroll.ReadValue().y;
            for (int i=0;i<8;i++)
                if (k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) digit=i;
#else
            move = new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                               (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            look = new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*15f;
            tab = Input.GetKeyDown(KeyCode.Tab);
            escape = Input.GetKeyDown(KeyCode.Escape);
            click = Input.GetMouseButtonDown(0);
            run = Input.GetKey(KeyCode.LeftShift);
            use = Input.GetKey(KeyCode.E);
            take = Input.GetKeyDown(KeyCode.R);
            wheel = Input.mouseScrollDelta.y;
            for (int i=0;i<8;i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) digit=i;
#endif
            if (escape) { Mode(false, !opened && !free); return; }
            if (tab) { Mode(!opened, false); return; }
            if (digit >= 0 && digit < bag.Size) bag.Select(digit);
            if (opened) return;
            if (free || Cursor.lockState != CursorLockMode.Locked)
            {
                if (click) Mode(false,false);
                return;
            }
            if (wheel != 0) bag.Select(bag.Index + (wheel > 0 ? -1 : 1));
            transform.Rotate(0, look.x*sensitivity, 0);
            pitch = Mathf.Clamp(pitch - look.y*sensitivity,-82,82);
            eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
            float dt = Time.deltaTime;
            gravity = body.isGrounded ? -2f : Mathf.Max(-40,gravity-20*dt);
            var direction = transform.right * move.x + transform.forward * move.y;
            body.Move((direction.normalized * (run?sprint:walk) + Vector3.up*gravity)*dt);

            ShopTarget next = null;
            if (Physics.Raycast(eye.transform.position, eye.transform.forward,
                out RaycastHit hit, reach, mask, QueryTriggerInteraction.Ignore))
                next = hit.collider.GetComponentInParent<ShopTarget>();
            if (next && !next.isActiveAndEnabled) next = null;
            if (!use || target != next || take || digit >= 0 || wheel != 0)
            { progress = 0; consumed = false; }
            target = next;
            if (!target) return;
            if (take) { Notify(target.Take(bag)); return; }
            if (!use || consumed) return;
            progress += dt;
            if (!target.Repeat || progress >= holdTime)
            {
                consumed = !target.Repeat;
                progress = 0;
                Notify(target.Use(bag));
            }
        }

        void Panel(float x,float y,float w,float h,string label,bool accent = false)
        {
            GUI.color = accent ? new Color(.13f,.43f,.37f,.97f) : new Color(.08f,.12f,.14f,.94f);
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x,y,w,h),label,text);
        }
        void OnGUI()
        {
            if (!bag) return;
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter, fontSize=17 };
                text.normal.textColor = Color.white;
                if (koreanFont) text.font = koreanFont;
            }
            float scale = Mathf.Min(Screen.width/960f,Screen.height/600f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float cx = Screen.width/(2*scale), cy = Screen.height/(2*scale);
            Panel(16,16,250,40,till ? $"소담 떡집     {till.Cash:N0} 냥" : "소담 떡집");
            Panel(2*cx-362,16,346,40,"Tab  가방     1–8 / 휠  선택     Esc  커서");
            if (opened)
            {
                Panel(cx-282,cy-240,564,480,"");
                Panel(cx-266,cy-224,532,44,"가방    ·    클릭으로 선택    /    Tab 닫기",true);
                scroll = GUI.BeginScrollView(new Rect(cx-266,cy-166,532,380),scroll,
                    new Rect(0,0,502,bag.Size*46));
                for (int i=0;i<bag.Size;i++)
                {
                    Goods g = bag.At(i);
                    string info = g.Empty ? "빈 칸" : $"{g.Label}    {StoreShelf.TypeName(g.product.storage)}   개당 {g.product.Price(g.grade)}냥";
                    Panel(0,i*46,502,42,$"{i+1}     {info}",i==bag.Index);
                    if (GUI.Button(new Rect(0,i*46,502,42),"",GUIStyle.none)) bag.Select(i);
                }
                GUI.EndScrollView();
            }
            else if (free || Cursor.lockState != CursorLockMode.Locked)
                Panel(cx-155,cy-24,310,48,"클릭하여 돌아가기");
            else
            {
                GUI.Label(new Rect(cx-10,cy-12,20,24),"+",text);
                if (expiry > Time.time) Panel(cx-220,cy+45,440,36,notice,true);
                if (target) Panel(cx-340,cy*2-122,680,40,target.Prompt(bag));
                if (progress>0) Panel(cx-340,cy*2-82,680*Mathf.Clamp01(progress/holdTime),5,"",true);
                Panel(cx-220,cy*2-64,440,44,$"[ {bag.Index+1} ]   {bag.Current.Label}",true);
            }
            GUI.matrix = old;
        }
    }
}
