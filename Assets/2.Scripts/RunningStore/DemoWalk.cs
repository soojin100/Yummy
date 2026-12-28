using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Oisiku.Boxes
{
    // 독립 테스트 씬에서만 사용한다.
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-50)]
    public sealed class DemoWalk : MonoBehaviour
    {
        public Camera view;
        CharacterController body;
        float pitch=15;
        void Start(){body=GetComponent<CharacterController>(); Lock(true);}
        void OnDisable()=>Lock(false);

        void Push(BoxInput input,Vector2 move,float turn)
        {
            var cart=input.Pushing;
            var offset=cart.Handle-transform.position;
            offset.y=0;
            if(offset.magnitude>.06f)
            {
                body.Move(Vector3.ClampMagnitude(offset,3f*Time.deltaTime));
                return;
            }
            var rotation=Quaternion.Euler(0,Mathf.Clamp(turn,-5,5),0)*transform.rotation;
            var step=rotation*new Vector3(move.x,0,move.y).normalized*Mathf.Min(.08f,Time.deltaTime*1.9f);
            var point=transform.position+step+rotation*Vector3.forward*.77f;
            point.y=cart.transform.position.y;
            if(!cart.ClearAt(point,rotation)) return;
            var start=transform.position;
            body.Move(step);
            point+=transform.position-start-step;
            point.y=cart.transform.position.y;
            if(!cart.ClearAt(point,rotation)){body.Move(start-transform.position);return;}
            transform.rotation=rotation;
            cart.transform.SetPositionAndRotation(point,rotation);
        }
        void Lock(bool locked)
        {
            Cursor.lockState=locked?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!locked;
            var input=GetComponent<BoxInput>();
            if(input) {input.blocked=!locked; if(locked) input.skipClickFrame=Time.frameCount;}
        }
        void Update()
        {
            if(GetComponent<BoxInput>().atCounter) return;
            Vector2 look,move;
            bool escape,click;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            var m=Mouse.current;
            if(k==null || m==null) return;
            escape=k.escapeKey.wasPressedThisFrame;
            click=m.leftButton.wasPressedThisFrame;
            look=m.delta.ReadValue()*.12f;
            move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
                             (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
#else
            escape=Input.GetKeyDown(KeyCode.Escape);
            click=Input.GetMouseButtonDown(0);
            look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2;
            move=new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
#endif
            if(escape){if(!GetComponent<BoxInput>().blocked) Lock(false);return;}
            if(Cursor.lockState!=CursorLockMode.Locked){Lock(click);return;}
            pitch=Mathf.Clamp(pitch-look.y,-70,70);
            var input=GetComponent<BoxInput>();
            if(input.Pushing)
            {
                view.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Push(input,move,look.x);
                return;
            }
            transform.Rotate(0,look.x,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            body.SimpleMove((transform.forward*move.y+transform.right*move.x).normalized*3.5f);
        }
    }
}
