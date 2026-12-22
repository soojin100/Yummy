using System;
using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    [Serializable]
    public struct Goods
    {
        public StoreProduct product;
        public Quality grade;
        public int count;
        public bool Empty => !product || count <= 0;
        public bool Matches(Goods other) => product == other.product && grade == other.grade;
        public string Label => Empty ? "—" : $"{product.title}  {grade}급  × {count}";

        // 한 슬롯에서 다른 슬롯으로 실제 옮겨진 개수만 차감한다.
        public static int Move(ref Goods from, ref Goods to, int request, int capacity)
        {
            if (request <= 0 || from.Empty || (!to.Empty && !to.Matches(from))) return 0;
            int current = to.Empty ? 0 : to.count;
            int n = Math.Min(Math.Min(request, from.count), capacity - current);
            if (n <= 0) return 0;
            to = new Goods { product = from.product, grade = from.grade, count = current + n };
            from.count -= n;
            if (from.count == 0) from = default;
            return n;
        }
    }

    public sealed class StoreBag : MonoBehaviour
    {
        [SerializeField] Goods[] slots = new Goods[8];
        public int Size => slots.Length;
        public int Index { get; private set; }
        public Goods Current => slots[Index];
        public Goods At(int i) => slots[i];
        public void Select(int i) => Index = (i % Size + Size) % Size;
        void Awake()
        {
            if (slots == null || slots.Length == 0) slots = new Goods[8];
        }

        public int Receive(ref Goods source)
        {
            if (source.Empty) return 0;
            int first = -1, total = 0;
            int limit = Mathf.Max(1, source.product.stackLimit);
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < Size && !source.Empty; i++)
            {
                if (slots[i].Empty != (pass == 1)) continue;
                int moved = Goods.Move(ref source, ref slots[i], source.count, limit);
                if (moved > 0 && first < 0) first = i;
                total += moved;
            }
            if (first >= 0) Select(first);
            return total;
        }

        public int Place(ref Goods target, int request, int limit) =>
            Goods.Move(ref slots[Index], ref target, request, limit);
    }
}
