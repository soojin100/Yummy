using UnityEngine;
using System.Collections.Generic;
using System;
using System.Text.RegularExpressions;

namespace Oisiku.Boxes
{
    internal sealed class InteractionActionData
    {
        internal string Key { get; }
        internal string Description { get; }

        internal InteractionActionData(string key, string description)
        {
            Key = key ?? "";
            Description = description ?? "";
        }
    }

    internal sealed class InteractionPromptData
    {
        internal string TargetName { get; private set; } = "";
        internal readonly List<InteractionActionData> Actions = new();
        internal bool Visible
        {
            get
            {
                for(int i=0;i<Actions.Count;i++)
                    if(!string.IsNullOrEmpty(Actions[i].Key)) return true;
                return false;
            }
        }

        internal void Clear()
        {
            TargetName = "";
            Actions.Clear();
        }

        internal void Set(string targetName, string rawActions)
        {
            Clear();
            TargetName = targetName?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(rawActions)) return;

            // authored prompt는 일부가 '·'로, 일부가 공백만으로 여러 행동을
            // 연결한다. 키 토큰을 경계로 분해해야 각 행동이 독립 카드와
            // 독립 키 아이콘을 갖는다.
            var parts = Regex.Split(rawActions.Replace("·", "|"),
                @"(?=(?:좌클릭|우클릭|[EFGQRXZ])\s)");
            foreach (var raw in parts)
            {
                var part = raw.Trim().Trim('|').Trim();
                if (part.Length == 0) continue;
                var key = KeyFor(part);
                var description = DescriptionFor(part, key);
                if (description.Length > 0) Actions.Add(new InteractionActionData(key, description));
            }
        }

        static string KeyFor(string action)
        {
            if (action.StartsWith("좌클릭", StringComparison.Ordinal)) return "LMB";
            if (action.StartsWith("우클릭", StringComparison.Ordinal)) return "RMB";
            if (action.StartsWith("E", StringComparison.Ordinal)) return "E";
            if (action.StartsWith("F", StringComparison.Ordinal)) return "F";
            if (action.StartsWith("G", StringComparison.Ordinal)) return "G";
            if (action.StartsWith("Q", StringComparison.Ordinal)) return "Q";
            if (action.StartsWith("R", StringComparison.Ordinal)) return "R";
            if (action.StartsWith("X", StringComparison.Ordinal)) return "X";
            if (action.StartsWith("Z", StringComparison.Ordinal)) return "Z";
            return "";
        }

        static string DescriptionFor(string action, string key)
        {
            if (action.StartsWith("좌클릭", StringComparison.Ordinal)) return action.Substring(3).Trim();
            if (action.StartsWith("우클릭", StringComparison.Ordinal)) return action.Substring(3).Trim();
            if (key.Length > 0) return action.Substring(1).Trim();
            return action;
        }
    }

    public sealed partial class BoxInput
    {
        [Min(.2f)] public float eatSeconds=1.1f;
        [Range(1f,5f)] public float outlinePixels=2f;
        internal string FocusName {get;private set;}="";
        internal string FocusAction {get;private set;}="";
        internal InteractionPromptData FocusPrompt { get; } = new();
        Transform focusTarget;
        Transform scannedObject;
        string scannedName="";
        int packIndex;
        HoverOutline outline;
        readonly List<MeshRenderer> focusParts=new();
        internal bool HasFocusTarget => focusTarget;
        // 조준 레이가 바닥/허공으로 빠져도 손에 든 물건의 이름·설명 카드는
        // 유지한다. 소지 중인 물건은 월드 포인트가 없어도 고정 HUD에 표시된다.
        internal bool HasFocusPoint => focusTarget || hitValid || (bag && bag.Held && bag.Held.kind!=BoxKind.Basket);
        internal Vector3 FocusPoint
        {
            get
            {
                if(hitValid) return hitPoint;
                if(!focusTarget) return hitPoint;
                var renderers=focusTarget.GetComponentsInChildren<Renderer>(true);
                if(renderers.Length==0) return focusTarget.position;
                var bounds=renderers[0].bounds;
                for(int i=1;i<renderers.Length;i++) bounds.Encapsulate(renderers[i].bounds);
                return new Vector3(bounds.center.x,bounds.max.y,bounds.center.z);
            }
        }

        void LateUpdate()
        {
            outline??=new HoverOutline();
            outline.Draw(view,blocked || atCounter || Pushing || !hitValid ? null : focusTarget,outlinePixels);
        }
        BoxStand AimedCarton(ShopFixture shelf)
        {
            var ray=new Ray(view.transform.position,view.transform.forward);
            BoxStand fallback=null;
            float near=distance;
            foreach(var level in shelf.slots)
            {
                if(!level.Occupant || level.Covered || level.reservedBy) continue;
                if(level.Occupant.TryGetComponent<BoxCollider>(out var shape) &&
                    shape.Raycast(ray,out var hit,near))
                {near=hit.distance;fallback=level;}
            }
            return fallback;
        }
        // Item models have no gameplay colliders. Test their visible geometry only
        // inside the storage unit hit by the interaction ray.
        bool HitItem(Transform item,ref float nearest)
        {
            if(!item || !item.gameObject.activeInHierarchy) return false;
            item.GetComponentsInChildren(false,focusParts);
            var ray=new Ray(view.transform.position,view.transform.forward);
            bool found=false;
            foreach(var part in focusParts)
            {
                if(!part.enabled || !part.bounds.IntersectRay(ray,out float t) || t>=nearest) continue;
                nearest=t;found=true;
            }
            return found;
        }
        void ResolveFocus()
        {
            focusTarget=null;FocusName="";FocusAction="";FocusPrompt.Clear();packIndex=-1;
            if(blocked || atCounter || !view) return;
            if(!hitValid)
            {
                if(bag.Held && bag.Held.kind!=BoxKind.Basket)
                {
                    FocusName=bag.Held.Label;
                    var heldAction = bag.Held.ingredients && !bag.Held.single ? "E  상자 열기" :
                        bag.Held.single ? (bag.Held.ingredients ? "우클릭  한 팩 내려놓기" : "E 꾹  떡 먹기") : "";
                    FocusAction = "Q  내려놓기   ·   G  던지기" +
                        (heldAction.Length>0 ? "   ·   "+heldAction : "");
                    FocusPrompt.Set(FocusName, FocusAction);
                }
                return;
            }
            Transform target=null;
            string name="", action="";
            float nearest=distance;
            var raw=rawShelf?rawShelf:box?box.ingredients:null;
            if(raw && (raw.IsShelf || raw.Opened) && (!box || !box.single))
            {
                for(int i=0;i<raw.Count;i++)
                    if(HitItem(raw.PackAt(i),ref nearest)) packIndex=i;
                if(packIndex>=0)
                {
                    target=raw.PackAt(packIndex);
                    name=raw.Item.Name;
                    action="우클릭  한 팩 집기";
                }
            }
            if(!target && slot && slot.pieces!=null)
            {
                for(int i=0;i<Mathf.Min(slot.Available,slot.pieces.Length);i++)
                {
                    var cake=slot.pieces[i];
                    if(cake && HitItem(cake.transform,ref nearest))
                    {
                        target=cake.transform;
                        name=slot.ProductName+"  "+slot.Grade+"급";
                        action="우클릭  한 개 집기";
                    }
                }
            }
            if(!target && box && box.tray!=null)
            {
                for(int i=0;i<Mathf.Min(box.Quantity,box.tray.Capacity);i++)
                {
                    var cake=box.tray[i];
                    if(cake && HitItem(cake.transform,ref nearest))
                    {
                        target=cake.transform;
                        name=box.itemName+"  "+box.grade+"급";
                        action="우클릭  한 개 집기";
                    }
                }
            }
            if(!target)
            {
                if(box)
                {
                    target=box.transform;
                    name=box.kind==BoxKind.Basket?"장바구니":box.single?box.Label:
                        box.ingredients?box.itemName+" 상자":box.tray!=null && box.Quantity==0?"빈 쟁반":box.Label;
                    action=box.ingredients && !box.single?(box.ingredients.Opened?"좌클릭  상자 집기   ·   우클릭  한 팩 집기":"E  상자 열기   ·   좌클릭  집기"):"좌클릭  집기";
                    if(box.Stand || fixture) action+="   ·   F  거치대 이동";
                }
                else if(fixture){target=fixture.transform;name=FurnitureName(fixture.id);action=fixture.IsKitchen?"E  작업   ·   F  이동":"F  이동";}
                else if(trayRack){target=trayRack.transform;name=trayRack.mobile?"쟁반 운반대":"쟁반 거치대";action="F  이동";}
                else if(rawShelf){target=rawShelf.transform.parent;name=IngredientContainer.Temperature(rawShelf.storage)+" 재료 보관대";action=rawShelf.Count>0?"우클릭  "+rawShelf.Item.Name+" 한 팩 집기   ·   F  이동":"F  이동";}
                else if(slot){target=slot.transform;name=FurnitureName((int)slot.storage);action=slot.Available>0?"우클릭  "+slot.ProductName+" 한 개 집기   ·   F  이동":"F  이동";}
                else if(table){target=table.transform;name="식탁";action=Prompt;}
                else if(bin){target=bin.transform;name="쓰레기통";action=Prompt;}
                else if(counter){target=counter.transform;name="계산대";action=Prompt;}
                else if(shipment){target=shipment.transform;name=shipment.label+" 배송 상자";action=Prompt;}
                else if(piece){target=piece.transform;name="포장할 떡";action=Prompt;}
                else if(stand)
                {
                    target=stand.transform;
                    name="진열대";
                    action=box ? "좌클릭  "+box.Label+" 가져오기" : bag.Held ? "좌클릭  진열대에 놓기" : "";
                }
            }
            // Some authored fixtures expose the interaction prompt through a
            // child collider while the gameplay component is on a sibling/root.
            // Preserve the prompt and use the hit renderer as the visual focus.
            if(!target && hitValid && !string.IsNullOrWhiteSpace(Prompt) && scannedObject)
            {
                target=scannedObject;
                name=string.IsNullOrWhiteSpace(scannedName)?scannedObject.name:scannedName;
                action=Prompt;
            }
            var held=bag.Held;
            if(held && held.kind!=BoxKind.Basket)
            {
                if(!target) name=held.Label;
                string heldAction;
                if(held.single)
                {
                    heldAction = bin ? "E  "+held.itemName+" 버리기" :
                        held.ingredients ? "우클릭  한 팩 내려놓기" :
                        (slot ? "우클릭  진열   ·   " : "") + "E 꾹  떡 먹기";
                }
                else
                {
                    heldAction = "";
                }
                // Q/G are real global actions for every non-basket carried box.
                // The previous branch replaced them with the target prompt for
                // multi-item boxes, so the UI lied about the available controls.
                var carryActions = "Q  내려놓기   ·   G  던지기";
                action = string.IsNullOrWhiteSpace(action)
                    ? carryActions + (heldAction.Length>0 ? "   ·   "+heldAction : "")
                    : carryActions + "   ·   " + action + (heldAction.Length>0 ? "   ·   "+heldAction : "");
            }
            else if(held && target) action=Prompt;
            if(active==bin && bin && source) action=Prompt;
            focusTarget=target;
            FocusName=PrettyFurnitureName(name);
            FocusAction=action;
            FocusPrompt.Set(FocusName, FocusAction);
        }
    }
}
