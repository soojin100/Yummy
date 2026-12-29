using System.Collections.Generic;
using UnityEngine;
using Row = RainbowBridge.RiceIngredientTable.Row;

namespace Oisiku.Boxes
{
    // A package keeps its remaining grams and accumulated heat exposure through every transfer.
    public sealed class IngredientContainer : MonoBehaviour
    {
        public BoxStorage storage;
        public const int Capacity = 8;
        sealed class Pack
        {
            internal int grams;
            internal float damage;
            internal Transform model;
            internal float flight;
            internal Vector3 origin;
        }
        readonly List<Pack> packs = new();
        CarryBox box;
        StoreKitchen kitchen;
        Transform lid;
        public Row Item { get; private set; }
        public bool Opened { get; private set; }
        public int Count => packs.Count;
        public int Grams
        {
            get { int sum = 0; foreach (var p in packs) sum += p.grams; return sum; }
        }
        public int Value => Item == null ? 0 : Mathf.RoundToInt(Item.PricePerKg * Grams / 1000f);
        internal StoreWorker worker;
        internal CarryBox Crate => box;
        internal bool IsShelf => !box;
        internal bool CanStock(Row row) => !box && storage == Needs(row) && Count < Capacity &&
            !GetComponent<DisplaySlot>() && (Item == null || Item.ID == row.ID);
        internal static string Temperature(BoxStorage type) =>
            type == BoxStorage.Frozen ? "냉동" : type == BoxStorage.Refrigerated ? "냉장" : "실온";
        internal static BoxStorage Needs(Row row) => (BoxStorage)row.Storage;
        public static int Price(Row row) => Mathf.CeilToInt((long)row.PricePerKg * row.PackGrams * Capacity / 1000f);
        float UnsafeSeconds => Item == null || (int)storage >= Item.Storage ? 0 :
            storage == BoxStorage.Refrigerated ? Item.SpoilSeconds * 2 : Item.SpoilSeconds;
        internal string Label
        {
            get
            {
                if (Item == null) return Temperature(storage) + " 재료 보관대 · 비어 있음";
                string warning = "";
                if (Count > 0 && UnsafeSeconds > 0)
                {
                    float worst = 0;
                    foreach (var p in packs) worst = Mathf.Max(worst, p.damage);
                    warning = $" · 변질 {Mathf.CeilToInt((1 - worst) * UnsafeSeconds)}초";
                }
                if(box && box.single) return $"{Item.Name} {Grams}g"+warning;
                return (box ? (Opened ? "열림 " : "닫힘 ") : Temperature(storage) + " 재료 보관대 · ") +
                    $"{Item.Name} · {Temperature(Needs(Item))} 보관" + warning;
            }
        }

        internal void Bind(StoreKitchen owner, CarryBox crate = null, Row row = null)
        {
            kitchen = owner;
            box = crate;
            if (!box) return;
            Item = row;
            box.ingredients = this;
            storage = BoxStorage.Normal;
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            MakeCarton();
            for (int i = 0; i < Capacity; i++)
            {
                var pack = new Pack { grams = row.PackGrams, model = kitchen.Model(row, transform) };
                packs.Add(pack);
                Place(pack, i, false);
                pack.model.gameObject.SetActive(false);
            }
            Sync();
        }

        void MakeCarton()
        {
            Transform Board(string title, Vector3 pos, Vector3 size)
            {
                var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                board.name = title;
                board.GetComponent<Collider>().enabled = false;
                board.transform.SetParent(transform, false);
                board.transform.localPosition = pos;
                board.transform.localScale = size;
                var renderer = board.GetComponent<Renderer>();
                renderer.sharedMaterial = kitchen.Carton;
                var style = new MaterialPropertyBlock();
                var color = new Color(.74f, .47f, .23f);
                style.SetColor("_Color",color);
                style.SetColor("_BaseColor",color);
                renderer.SetPropertyBlock(style);
                return board.transform;
            }
            Board("Base", Vector3.down * .092f, new Vector3(.5f,.016f,.36f));
            foreach (int side in new[] { -1, 1 })
            {
                Board("Side", new Vector3(side*.242f,0,0), new Vector3(.016f,.19f,.36f));
                Board("Edge", new Vector3(0,0,side*.172f), new Vector3(.48f,.19f,.016f));
            }
            lid = new GameObject("Hinge").transform;
            lid.SetParent(transform,false);
            lid.localPosition = new Vector3(0,.105f,.18f);
            var top = Board("Lid",Vector3.up*.105f,new Vector3(.5f,.02f,.36f));
            top.SetParent(lid,false);
            top.localPosition = Vector3.back*.18f;
        }

        internal Transform PackAt(int index)=>index>=0 && index<Count ? packs[index].model : null;

        bool Locked=>worker || (box && box.Stand && (box.Stand.reservedBy || box.Stand.Covered));

        internal string TakePack(FiveBoxInventory bag,int index)
        {
            if(Locked) return "직원 사용 중 또는 위에 상자가 있습니다";
            if(box && (!Opened || box.single)) return "상자를 먼저 열어 주세요";
            if(Count==0) return "남아 있는 재료가 없습니다";
            if(!bag.handPoint || bag.Occupied) return "빈 슬롯을 선택하세요";
            if(index<0 || index>=Count) index=Count-1;
            var pack=packs[index];
            var item=Item;
            var obj=new GameObject(item.Name);
            var one=obj.AddComponent<CarryBox>();
            one.single=true;
            var shape=obj.GetComponent<BoxCollider>();
            shape.size=new Vector3(.19f,.23f,.19f);
            shape.center=Vector3.up*.11f;
            if(!bag.TryPickUp(one)){Destroy(obj);return "빈 슬롯을 선택하세요";}
            if(!box && !kitchen.Pantry.RemoveGrams(item.ID,pack.grams))
            {
                bag.RemoveHeld(one);one.DisposeBox();return "재료 재고를 확인하세요";
            }
            packs.RemoveAt(index);
            for(int i=index;i<Count;i++) Place(packs[i],i,false);
            Sync();
            var hand=obj.AddComponent<IngredientContainer>();
            hand.kitchen=kitchen;
            hand.box=one;
            one.ingredients=hand;
            hand.Item=item;
            hand.Opened=true;
            hand.packs.Add(pack);
            hand.Place(pack,0,false);
            hand.Sync();
            kitchen.TrackPack(hand);
            return item.Name+" 한 팩 · 우클릭으로 다시 놓기";
        }

        internal string PutPack(FiveBoxInventory bag)
        {
            var one=bag.Held;
            if(!one || !one.single || !one.ingredients || one.ingredients.Count!=1) return "재료 한 팩을 들어 주세요";
            if(Locked) return "직원 사용 중 또는 위에 상자가 있습니다";
            if(box && (box.single || !Opened)) return "열린 상자에 넣어 주세요";
            if(Count>=Capacity) return "공간이 가득 찼습니다";
            var from=one.ingredients;
            if(Item!=null && Item.ID!=from.Item.ID) return "같은 재료만 놓을 수 있습니다";
            var pack=from.packs[0];
            if(!box && !kitchen.Pantry.AddGrams(from.Item.ID,pack.grams)) return "재료 재고를 확인하세요";
            Item=from.Item;
            from.packs.Clear();
            packs.Add(pack);
            Place(pack,Count-1,true);
            Sync();
            bag.RemoveHeld(one);
            one.DisposeBox();
            return Item.Name+" 한 팩을 놓았습니다";
        }

        internal void Open()
        {
            if (!box || Opened) return;
            Opened = true;
            foreach (var p in packs) p.model.gameObject.SetActive(true);
        }

        internal string Error(IngredientContainer crate, bool recover)
        {
            if (!crate || !crate.box || crate.box.single) return "재료 상자를 선택하세요";
            if (!crate.Opened) return "E로 상자를 먼저 여세요";
            if (GetComponent<DisplaySlot>()) return "떡 전용 진열대입니다";
            if (Item != null && Item.ID != crate.Item.ID) return "같은 재료만 옮길 수 있습니다";
            if (recover ? Count == 0 : crate.Count == 0) return "옮길 재료가 없습니다";
            if (recover ? crate.Count >= Capacity : Count >= Capacity) return "공간이 가득 찼습니다";
            return null;
        }

        internal bool Transfer(IngredientContainer crate, bool recover)
        {
            if (Error(crate, recover) != null) return false;
            var from = recover ? this : crate;
            var to = recover ? crate : this;
            var pack = from.packs[^1];
            var item = crate.Item;
            if (recover ? !kitchen.Pantry.RemoveGrams(item.ID, pack.grams) :
                !kitchen.Pantry.AddGrams(item.ID, pack.grams)) return false;
            from.packs.RemoveAt(from.Count - 1);
            to.Item = item;
            to.packs.Add(pack);
            to.Place(pack, to.Count - 1, true);
            Sync();
            crate.Sync();
            return true;
        }

        Vector3 Position(int i)
        {
            if (box && box.single) return Vector3.zero;
            if (box) return new Vector3((i%4-1.5f)*.115f,-.077f,(i/4-.5f)*.157f);
            return new Vector3((i%4-1.5f)*.169f,.005f,(i/4-.5f)*.234f);
        }

        void Place(Pack pack, int i, bool animate)
        {
            pack.origin = pack.model.position;
            pack.model.SetParent(transform,false);
            pack.model.localRotation = Quaternion.identity;
            pack.model.localScale = Vector3.one * (box ? (box.single ? .9f : .48f) : .72f);
            pack.flight = animate ? .24f : 0;
            if (animate) pack.model.position = pack.origin;
            else pack.model.localPosition = Position(i);
        }

        void LateUpdate()
        {
            if (lid && Opened)
                lid.localRotation = Quaternion.RotateTowards(lid.localRotation, Quaternion.Euler(158,0,0), Time.deltaTime*460);
            for (int i=0; i<Count; i++)
            {
                var pack = packs[i];
                if (pack.flight <= 0) continue;
                pack.flight = Mathf.Max(0,pack.flight-Time.deltaTime);
                float t = 1-pack.flight/.24f;
                pack.model.position = Vector3.Lerp(pack.origin,transform.TransformPoint(Position(i)),t)
                    + Vector3.up*(.23f*4*t*(1-t));
            }
        }

        void Sync()
        {
            if (box)
            {
                box.SetContents("raw:"+Item.ID,Item.Name,BoxKind.Ingredient,Needs(Item),BoxGrade.B,Count);
                return;
            }
            if (Count == 0) Item = null;
        }

        void RemoveAt(int i)
        {
            Destroy(packs[i].model.gameObject);
            packs.RemoveAt(i);
            for (int j=i; j<Count; j++) Place(packs[j],j,false);
            Sync();
        }

        // Pantry already debited the recipe at the cabinet. Only reconcile the visible packages here.
        internal int Consume(int grams)
        {
            while (grams > 0 && Count > 0)
            {
                int index = 0;
                for (int i=1; i<Count; i++)
                    if (packs[i].damage > packs[index].damage) index=i;
                var p = packs[index];
                int used = Mathf.Min(grams,p.grams);
                grams -= used;
                p.grams -= used;
                if (p.grams == 0) RemoveAt(index);
            }
            return grams;
        }

        internal void Age(float seconds)
        {
            float limit = UnsafeSeconds;
            if (limit <= 0 || Count == 0) return;
            for (int i=Count-1; i>=0; i--)
            {
                var p = packs[i];
                p.damage += seconds / limit;
                if (p.damage < 1) continue;
                if (!box) kitchen.Pantry.RemoveGrams(Item.ID,p.grams);
                kitchen.Spoiled(Item,p.grams);
                RemoveAt(i);
                if(box && box.single)
                {
                    if(box.Owner) box.Owner.ForgetSpoiled(box);
                    box.DisposeBox();
                }
            }
        }
    }
}
