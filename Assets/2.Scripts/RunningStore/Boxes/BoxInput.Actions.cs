using UnityEngine;

namespace Oisiku.Boxes
{
    public sealed partial class BoxInput
    {
        internal void LetGo()
        {
            if(Pushing) Pushing.ReleaseDriver(this);
            Pushing=null;
        }

        bool AtCartHandle()
        {
            var delta=trayRack.Handle-transform.position;
            delta.y=0;
            return delta.magnitude<=.68f && Vector3.Dot(transform.position-trayRack.transform.position,
                trayRack.transform.rotation*trayRack.HandleOffset.normalized)>=Mathf.Min(.38f,trayRack.HandleOffset.magnitude*.5f);
        }

        void HoldCart()
        {
            if(bag.Occupied){Say("빈 슬롯을 선택하세요");return;}
            if(!AtCartHandle())
            {Say("청록색 손잡이 뒤로 가까이 오세요");return;}
            if(!trayRack.Claim(this)){Say("직원이 사용 중입니다");return;}
            StopHold();
            Pushing=trayRack;
            transform.rotation=trayRack.transform.rotation;
        }
        internal void TakeOne(DisplaySlot shelf,CarryBox carton)
        {
            if(bag.Occupied || (!shelf && (!carton || carton.single || !carton.CanDisplay))) return;
            if(!bag.handPoint || (shelf && shelf.Available==0) ||
                (carton && carton.Stand && carton.Stand.reservedBy)) return;
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.transform.localScale=new Vector3(.17f,.095f,.16f);
            var one=obj.AddComponent<CarryBox>();
            one.SetContents("","",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,0);
            if(!bag.TryPickUp(one)){Destroy(obj);return;}
            if(shelf)
            {
                if(!shelf.MoveOne(one,true)){bag.RemoveHeld(one);one.DisposeBox();return;}
                if(shelf.pieces!=null && shelf.pieces.Length>0 && shelf.pieces[0])
                    obj.GetComponent<Renderer>().sharedMaterial=shelf.pieces[0].sharedMaterial;
            }
            else
            {
                if (!carton.TryRemove(1))
                {
                    bag.RemoveHeld(one);
                    one.DisposeBox();
                    return;
                }
                one.SetContents(carton.itemId,carton.itemName,carton.kind,carton.storage,carton.grade,1);
            }
            var phone = shop ? shop.GetComponent<SupplyPhone>() : null;
            if(shop && shop.pricing && phone && shop.pricing.Recipe(one.itemId) is { } recipe)
            {
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_BaseColor",recipe.Tint);
                tint.SetColor("_Color",recipe.Tint);
                if(phone.carton)
                    obj.GetComponent<Renderer>().sharedMaterial=phone.carton;
                obj.GetComponent<Renderer>().SetPropertyBlock(tint);
                if(recipe.IsLayered && shop.pricing.cooking)
                    shop.pricing.cooking.ApplyLayers(obj.GetComponent<Renderer>(),recipe);
            }
            one.single=true;
            obj.name=one.Label;
        }
        void EndDelivery()
        {
            if(delivery) delivery.Release(this);
            if(carriedMeal) carriedMeal.Clear();
            carriedMeal=null;delivery=null;
        }
        DiningTable Pending()
        {
            foreach(var t in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
                if(t.Waiting && !t.Runner && t.Guest.Order.shelf==slot) return t;
            return null;
        }
        internal bool TargetsCrateOrCart()
        {
            Scan();
            return (trayRack && trayRack.mobile) || (box && box.ingredients);
        }
        public bool Interact()
        {
            if(blocked || atCounter) return false;
            Scan();
            var owner = kitchen ? kitchen : (shop ? shop.kitchen : FindFirstObjectByType<StoreKitchen>());
            if(carriedMeal) return true;
            var cabinet=scannedObject ? scannedObject.GetComponentInParent<Oisiku.IngredientCabinet>() : null;
            if(cabinet && owner)
                return owner.Work(6);
            var cookingTarget=scannedObject ? scannedObject.GetComponentInParent<Oisiku.SeolgiCooking>() : null;
            if(cookingTarget && owner)
            {
                var cookingStation=owner.AimedStation();
                if(cookingStation) return owner.Work(cookingStation.id-ShopFixture.FirstStation);
                if(!owner.Started) return owner.Work(6);
            }
            // 조리대 상호작용은 BoxInput.Interact의 공통 진입점에서
            // StoreKitchen.Work으로 넘겨야 한다. 기존에는 조리대가 Scan에서
            // 잡혀도 이 분기 자체가 없어 E 안내만 뜨고 조리 모드에 들어가지 않았다.
            if(fixture && fixture.IsKitchen && owner)
                return owner.Work(fixture.id-ShopFixture.FirstStation);
            // 조리대 위의 작업면 콜라이더가 ShopFixture의 자식이 아니거나
            // 다른 장식 콜라이더가 레이를 먼저 받은 경우에도 E 입력을
            // StoreKitchen의 동일한 조준 판정으로 연결한다. 별도 Update의
            // wasPressedThisFrame 재검사에 의존하지 않는 단일 진입 경로다.
            if(!fixture && owner)
            {
                var aimed=owner.AimedStation();
                if(aimed) return owner.Work(aimed.id-ShopFixture.FirstStation);
                if(!owner.Started && (Prompt.IndexOf("조리 시작",System.StringComparison.Ordinal)>=0 ||
                    Prompt.IndexOf("E 작업",System.StringComparison.Ordinal)>=0))
                {
                    return owner.Work(6);
                }
            }
            if(bin && bag.Held && bag.Held.single)
            {
                StopHold();
                Say(bin.Discard(bag.Held)?"폐기했습니다":"폐기할 수 없습니다");
                return true;
            }
            if(bag.Held && bag.Held.single) return false;
            var openBox=bag.Held && bag.Held.ingredients?bag.Held:box;
            if(!bin && openBox && openBox.ingredients)
            {
                StopHold();
                openBox.ingredients.Open();
                Say(openBox.Label);
                return true;
            }
            if(table && table.Dirty && table.Assign(this)){table.Finish(this);Say("식탁 정리 완료");return true;}
            if(slot && !bag.Held)
            {
                var t=Pending();
                if(t && t.Assign(this))
                {
                    StopHold();delivery=t;
                    carriedMeal=view.GetComponent<CheckoutTray>();
                    if(!carriedMeal) carriedMeal=view.gameObject.AddComponent<CheckoutTray>();
                    carriedMeal.handOffset=new Vector3(0,-.29f,.76f);
                    carriedMeal.Carry(t.Guest.Order);return true;
                }
            }
            if(counter){StopHold();counter.Use(this);return true;}
            if(!bin) return false;
            StopHold();until=0;
            if(bin.Accepts(bag.Held)){active=bin;source=bag.Held;}
            return true;
        }
        public void TickHold(bool down)
        {
            if(source && active==source && source.single && source.kind==BoxKind.Food)
            {
                if(!down || blocked || bin || source!=bag.Held){StopHold();return;}
                elapsed+=Time.deltaTime;
                float progress=Mathf.Clamp01(elapsed/Mathf.Max(.2f,eatSeconds));
                FocusName=source.itemName;
                FocusAction=$"먹는 중  {Mathf.RoundToInt(progress*100)}%";
                FocusPrompt.Set(FocusName, FocusAction);
                if(progress<1) return;
                if(bag.RemoveHeld(source))
                {
                    Say(source.itemName+"을 먹었습니다");
                    source.DisposeBox();
                }
                StopHold();return;
            }
            if(!(active is WasteBin)) return;
            Scan();Advance(down);
        }
        void Advance(bool down)
        {
            if(!down || blocked || !active || !source || source!=bag.Held ||
                (active!=slot && active!=bin && active!=rawShelf)){StopHold();return;}
            elapsed+=Time.deltaTime;
            if(bin)
            {
                float duration=Mathf.Max(.2f,discardSeconds);
                Prompt="폐기   "+source.Label+"   "+Mathf.Min(100,(int)(100*elapsed/duration))+"%";
                if(elapsed<duration) return;
                Say(bin.Discard(source)?"폐기했습니다":"폐기할 수 없습니다");
                StopHold();return;
            }
            float step=Mathf.Max(.03f,pieceSeconds);
            while(elapsed>=step)
            {
                elapsed-=step;
                if(active is IngredientContainer rackSlot ? !rackSlot.Transfer(source.ingredients,recover) : !slot.MoveOne(source,recover)){StopHold();break;}
            }
        }
    }
}
