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
        DisplaySlot display;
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
            (!display || (display.Count == 0 && display.Reserved == 0)) && (Item == null || Item.ID == row.ID);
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
                if (Item == null) return Temperature(storage) + " · 빈 재료칸";
                string warning = "";
                if (Count > 0 && UnsafeSeconds > 0)
                {
                    float worst = 0;
                    foreach (var p in packs) worst = Mathf.Max(worst, p.damage);
                    warning = $" · 변질 {Mathf.CeilToInt((1 - worst) * UnsafeSeconds)}초";
                }
                return (box ? (Opened ? "열림 " : "닫힘 ") : Temperature(storage) + " ") +
                    $"{Item.Name} {Grams}g · {Temperature(Needs(Item))} 보관" + warning;
            }
        }

        internal void Bind(StoreKitchen owner, CarryBox crate = null, Row row = null)
        {
            kitchen = owner;
            box = crate;
            display = GetComponent<DisplaySlot>();
            if (display) storage = display.storage;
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

        internal void Open()
        {
            if (!box || Opened) return;
            Opened = true;
            foreach (var p in packs) p.model.gameObject.SetActive(true);
        }

        internal string Error(IngredientContainer crate, bool recover)
        {
            if (!crate || !crate.box) return "재료 상자를 선택하세요";
            if (!crate.Opened) return "E로 상자를 먼저 여세요";
            if (display && (display.Count > 0 || display.Reserved > 0)) return "판매 상품을 먼저 비우세요";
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
            if (box) return new Vector3((i%4-1.5f)*.115f,-.077f,(i/4-.5f)*.157f);
            if (display) return new Vector3((i%4-1.5f)*.24f,1.13f,(i/4-.5f)*.23f);
            return new Vector3((i%4-1.5f)*.169f,.005f,(i/4-.5f)*.234f);
        }

        void Place(Pack pack, int i, bool animate)
        {
            pack.origin = pack.model.position;
            pack.model.SetParent(transform,false);
            pack.model.localRotation = Quaternion.identity;
            pack.model.localScale = Vector3.one * (box ? .48f : display ? .94f : .72f);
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
            }
        }
    }
}
