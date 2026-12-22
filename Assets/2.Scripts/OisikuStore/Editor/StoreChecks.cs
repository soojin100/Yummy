using UnityEngine;
using UnityEditor;

namespace RainbowBridge.ShopPlay
{
    public static class StoreChecks
    {
        static void Check(bool ok, string step)
        {
            if (!ok) throw new System.Exception("검사 실패 - " + step);
        }

        [MenuItem("Tools/Oisiku/Check Inventory")]
        public static void Run()
        {
            var host = new GameObject("Temporary Store Checks");
            var item = ScriptableObject.CreateInstance<StoreProduct>();
            try
            {
                host.hideFlags = HideFlags.HideAndDontSave;
                item.stackLimit=24; item.basePrice=10;
                var bag=host.AddComponent<StoreBag>();
                var shelf=host.AddComponent<StoreShelf>();
                var goods=new Goods {product=item,grade=Quality.S,count=30};
                Check(bag.Receive(ref goods)==30 && goods.Empty &&
                    bag.At(0).count==24 && bag.At(1).count==6,"스택 분할");
                shelf.storage=Keeping.Frozen;
                shelf.Use(bag);
                Check(shelf.Stock.Empty && bag.Current.count==24,"보관 유형");
                shelf.storage=Keeping.Normal;
                shelf.capacity=8;
                shelf.Use(bag); shelf.Use(bag);
                Check(shelf.Stock.count==8 && bag.Current.count==16,"부분 진열");
                goods=new Goods {product=item,grade=Quality.B,count=1};
                bag.Receive(ref goods);
                shelf.Use(bag);
                Check(bag.Index==2 && bag.Current.count==1 && shelf.Stock.count==8,"등급 분리");
                Check(!shelf.Sell(9,out _) && shelf.Stock.count==8,"초과 판매 거절");
                Check(shelf.Sell(6,out long paid) && paid==84 && shelf.Stock.count==2,"판매 금액");
                shelf.Take(bag);
                Check(shelf.Stock.Empty && bag.At(0).count==18,"회수");
                goods=new Goods {product=item,grade=Quality.S,count=200};
                Check(bag.Receive(ref goods)==144 && goods.count==56,"가방 초과분 유지");
                Debug.Log("운영 기능 검사 8개 통과");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(item);
            }
        }
    }
}
