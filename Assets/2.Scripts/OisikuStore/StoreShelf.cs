using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    public sealed class StoreShelf : ShopTarget
    {
        public Keeping storage;
        [Min(1)] public int capacity = 24;
        [Min(1)] public int perHold = 6;
        [SerializeField] Goods stock;
        public Goods Stock => stock;
        public Renderer[] displayPieces;
        public static readonly List<StoreShelf> Active = new List<StoreShelf>();
        public override bool Repeat => true;
        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); Refresh(); }
        void OnDisable() => Active.Remove(this);
        public static string TypeName(Keeping k) =>
            k == Keeping.Normal ? "상온" : k == Keeping.Frozen ? "냉동" : "냉장";
        public override string Prompt(StoreBag bag) =>
            $"{TypeName(storage)} 진열대   {stock.Label} / {capacity}    [E 꾹] 진열   [R] 회수";
        public override string Use(StoreBag bag)
        {
            Goods item = bag.Current;
            if (item.Empty) return "상품이 있는 슬롯을 선택하세요";
            if (storage != item.product.storage) return TypeName(item.product.storage) + " 진열대가 필요합니다";
            if (!stock.Empty && !stock.Matches(item)) return "기존 상품과 종류 또는 등급이 다릅니다";
            int n = bag.Place(ref stock, perHold, capacity);
            Refresh();
            return n > 0 ? $"{n}개 진열 완료" : "진열대가 가득 찼습니다";
        }
        public override string Take(StoreBag bag)
        {
            if (stock.Empty) return "빈 진열대입니다";
            int n = bag.Receive(ref stock);
            Refresh();
            return n > 0 ? $"{n}개 회수" : "가방이 가득 찼습니다";
        }
        public bool Sell(int amount, out long income)
        {
            income = 0;
            if (amount <= 0 || stock.Empty || stock.count < amount) return false;
            income = (long)stock.product.Price(stock.grade) * amount;
            stock.count -= amount;
            if (stock.count == 0) stock = default;
            Refresh();
            return true;
        }
        void Refresh()
        {
            if (displayPieces == null) return;
            var colors = new MaterialPropertyBlock();
            if (!stock.Empty)
            {
                colors.SetColor("_BaseColor", stock.product.tint);
                colors.SetColor("_Color", stock.product.tint);
            }
            for (int i = 0; i < displayPieces.Length; i++)
            {
                var part = displayPieces[i];
                if (!part) continue;
                part.enabled = !stock.Empty && i < stock.count;
                if (part.enabled) part.SetPropertyBlock(colors);
            }
        }
    }
}
