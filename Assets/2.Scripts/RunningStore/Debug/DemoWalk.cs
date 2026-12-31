using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;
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
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        bool HitsInteractiveUI(Vector2 position)
        {
            var events = EventSystem.current;
            if(!events) return false;
            // Raycast current input: Update runs before the EventSystem updates its pointer cache.
            var pointer = new PointerEventData(events) { position=position };
            events.RaycastAll(pointer, uiHits);
            foreach(var hit in uiHits)
            {
                if(!hit.gameObject) continue;
                // Only the foremost hit receives pointer input; world hits must still relock.
                if(hit.module is not GraphicRaycaster) return false;
                var target = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit.gameObject)
                    ?? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject)
                    ?? ExecuteEvents.GetEventHandler<IDragHandler>(hit.gameObject);
                if(!target) return false;
                var selectable = target.GetComponent<Selectable>();
                if(selectable) return selectable.IsActive() && selectable.IsInteractable();
                var trigger = target.GetComponent<EventTrigger>();
                if(!trigger) return true;
                // Hover-only EventTriggers also implement click interfaces, but are decorative.
                foreach(var entry in trigger.triggers)
                    if(entry.eventID==EventTriggerType.PointerClick || entry.eventID==EventTriggerType.PointerDown
                        || entry.eventID==EventTriggerType.BeginDrag || entry.eventID==EventTriggerType.Drag)
                        return true;
                return false;
            }
            return false;
        }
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
            var start=transform.position;
            body.Move(step);
            var point=transform.position-rotation*cart.HandleOffset;
            point.y=cart.transform.position.y;
            if(!cart.TryMove(point,rotation)){body.Move(start-transform.position);return;}
            transform.rotation=rotation;
        }
        void Lock(bool locked)
        {
            Cursor.lockState=locked?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!locked;
            var input=GetComponent<BoxInput>();
            // Cursor capture is not a gameplay-input gate. StoreKitchen owns
            // BoxInput.blocked while cooking, picking, or viewing a modal UI.
            // Writing blocked here made an unlocked cursor disable E/F forever
            // because this method is called every frame until the next click.
            if(input && locked) input.skipClickFrame=Time.frameCount;
        }
        void Update()
        {
            if(GetComponent<BoxInput>().atCounter) return;
            Vector2 look,move,pointerPosition;
            bool escape,click;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            var m=Mouse.current;
            if(k==null || m==null) return;
            escape=k.escapeKey.wasPressedThisFrame;
            click=m.leftButton.wasPressedThisFrame;
            pointerPosition=m.position.ReadValue();
            look=m.delta.ReadValue()*.12f;
            move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
                             (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
#else
            escape=Input.GetKeyDown(KeyCode.Escape);
            click=Input.GetMouseButtonDown(0);
            pointerPosition=Input.mousePosition;
            look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2;
            move=new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
#endif
            if(escape){if(!GetComponent<BoxInput>().blocked) Lock(false);return;}
            if(Cursor.lockState!=CursorLockMode.Locked){Lock(click && !HitsInteractiveUI(pointerPosition));return;}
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
