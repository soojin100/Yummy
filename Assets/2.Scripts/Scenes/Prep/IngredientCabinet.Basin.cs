using UnityEngine;

namespace Oisiku
{
    public sealed partial class IngredientCabinet
    {
        public void EmptyBowl() => SetBowlReady(false);

        // 추가: 출발 때 이미 차감한 한 판에서 현재 반죽 몫만 계량한다.
        public void MeasureDough(RiceCakeTable.Row recipe, int index)
        {
            var table = TableManager.Instance.GetTable<RiceIngredientTable>();
            remaining.Clear();
            foreach (var entry in recipe.GramsPerTray)
            {
                int grams = recipe.GramsForDough(entry.Key, index);
                if (grams == 0) continue;
                var item = System.Array.Find(ingredients, candidate => candidate.id == entry.Key);
                if (item == null || table == null) continue;
                item.label = table.GetData(item.id).Name;
                remaining.Add(item);
            }
            total = mixCount = remaining.Count;
            mixed = 0;
        }

        // 추가: 한 판분에서 미리 덜어 둔 팥과 설탕은 가스레인지에서만 사용한다.
        public Transform TakeFilling(int id)
        {
            var item = remaining.Find(candidate => candidate.id == id);
            remaining.Remove(item);
            total--;
            mixCount--;
            return item.model;
        }

        public void ArrangeAtBasin()
        {
            int count = Mathf.Min(remaining.Count, slots == null ? 0 : slots.Length);
            for (int i = 0; i < count; i++)
                Place(remaining[i], slots[i], Vector3.zero);
        }

        public bool TickPour(float deltaTime, Vector2 pointer, bool clicked, out string hint)
        {
            if (pouring == null)
            {
                var target = PointedIngredient(pointer);
                hint = target == null ? "다라이 양옆의 재료를 하나씩 클릭하세요"
                    : target.label + (target.topping ? "   ·   찜기용으로 따로 두기" : "   ·   다라이에 넣기");
                if (!clicked || target == null) return false;

                pouring = target;
                start = target.model.position;
                elapsed = 0f;
            }

            elapsed += deltaTime;
            float t = Mathf.Clamp01(elapsed / pourSeconds);
            hint = pouring.label + (pouring.topping ? "   ·   토핑 준비 중" : "   ·   넣는 중");
            if (pouring.topping) MoveTopping(t);
            else PourIntoBowl(t);
            if (t < 1f) return false;

            if (pouring.topping)
            {
                Place(pouring, toppingShelf, ToppingPosition());
                setAside++;
            }
            else
            {
                mixed++;
                Place(pouring, pouring.shelf, Vector3.zero);
                portion.gameObject.SetActive(false);
            }

            remaining.Remove(pouring);
            pouring = null;
            if (HasTray) return false;
            SetBowlReady(true);
            return true;
        }

        private Vector3 ToppingPosition() => new Vector3(0f, 0f, (setAside - 1.5f) * 0.24f);

        private void MoveTopping(float t)
        {
            if (!toppingShelf || pouring == null || !pouring.model) return;
            Vector3 end = toppingShelf.TransformPoint(ToppingPosition());
            pouring.model.position = Vector3.Lerp(start, end, t) + Vector3.up * (0.28f * Mathf.Sin(t * Mathf.PI));
        }

        // 포장은 그릇 위에서 기울이고 내용물만 떨어뜨린다.
        private void PourIntoBowl(float t)
        {
            if (!bowl || !portion || pouring == null || !pouring.model) return;
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / 0.33f);
            float side = Mathf.Sign(bowl.InverseTransformPoint(start).x);
            Vector3 end = bowl.TransformPoint(new Vector3(side * 0.14f, 0.24f, 0f));
            pouring.model.position = Vector3.Lerp(start, end, lift);
            pouring.model.rotation = bowl.rotation * Quaternion.Euler(0f, 0f, side * 115f * lift);

            float fill = Mathf.InverseLerp(0.33f, 0.7f, t);
            portion.gameObject.SetActive(fill > 0f && fill < 1f);
            float fraction = (mixed + fill) / mixCount;
            flour.gameObject.SetActive(fraction > 0f);
            flour.localScale = flourScale * Mathf.Sqrt(fraction);
        }

        private void SetBowlReady(bool ready)
        {
            flour.localScale = flourScale;
            flour.gameObject.SetActive(ready);
            spatula.SetActive(ready);
            swirl.SetActive(ready);
            portion.gameObject.SetActive(false);
        }
    }
}
