using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    public sealed class StockCrate : ShopTarget
    {
        public Goods stock;
        public bool infiniteTestSupply;
        public override string Prompt(StoreBag bag) =>
            stock.Empty ? "빈 상자" : $"[E] 받기   {stock.Label}   {StoreShelf.TypeName(stock.product.storage)}";
        public override string Use(StoreBag bag)
        {
            if (stock.Empty) return "빈 상자입니다";
            Goods original = stock;
            int n = bag.Receive(ref stock);
            if (infiniteTestSupply) stock = original;
            if (stock.Empty) gameObject.SetActive(false);
            return n > 0 ? $"{original.product.title} {n}개 획득" : "가방이 가득 찼습니다";
        }
    }
}
