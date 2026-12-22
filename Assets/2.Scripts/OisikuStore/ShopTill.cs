using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    public sealed class ShopTill : ShopTarget
    {
        [Min(1)] public int packSize = 6;
        public long Cash { get; private set; }
        StoreShelf Find()
        {
            foreach (var s in StoreShelf.Active)
                if (s && s.gameObject.scene == gameObject.scene && !s.Stock.Empty &&
                    s.Stock.count >= packSize) return s;
            return null;
        }
        public override string Prompt(StoreBag bag)
        {
            var shelf = Find();
            return shelf ? $"[E] 포장 판매   {shelf.Stock.product.title} {packSize}개" :
                $"한 진열대에 상품을 {packSize}개 이상 진열하세요";
        }
        public override string Use(StoreBag bag)
        {
            var shelf = Find();
            if (!shelf || !shelf.Sell(packSize, out long value)) return "진열 수량 부족";
            Cash += value;
            return $"+{value:N0}냥   누적 {Cash:N0}냥";
        }
    }
}
