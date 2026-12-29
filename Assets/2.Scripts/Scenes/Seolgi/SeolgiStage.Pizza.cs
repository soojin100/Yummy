using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiStage
    {
        // 추가: 화면의 클릭 지점을 설기 표면에 투영한다. 바깥쪽 클릭은 재료를 소모하지 않는다.
        public void BeginToppings()
        {
            sauceBrush.gameObject.SetActive(false);
            pointer.gameObject.SetActive(false);
        }

        public bool TryPlaceTopping(Vector2 screen, bool olive, int number, int placed, out Vector2 point)
        {
            point = default;
            Transform board = pizzaBoard.transform;
            Ray ray = view.ScreenPointToRay(screen);
            var plane = new Plane(board.up, sauceLayer.transform.position);
            if (!plane.Raycast(ray, out float distance)) return false;

            Vector3 local = board.InverseTransformPoint(ray.GetPoint(distance));
            Vector2 edge = PizzaSize * 0.5f;
            if (Mathf.Abs(local.x) > edge.x || Mathf.Abs(local.z) > edge.y) return false;

            // 씬 배열은 올리브와 페페로니가 교대로 연결돼 있다.
            Renderer piece = toppings[number * 2 + (olive ? 0 : 1)];
            float radius = piece.transform.localScale.x * 0.5f;
            edge -= Vector2.one * radius;
            point = new Vector2(Mathf.Clamp(local.x, -edge.x, edge.x),
                                Mathf.Clamp(local.z, -edge.y, edge.y));
            piece.transform.localPosition = new Vector3(point.x, 0.113f + placed * 0.001f, point.y);
            Paint(piece, olive ? new Color32(51, 56, 32, 255) : new Color32(197, 42, 24, 255));
            piece.gameObject.SetActive(true);
            return true;
        }

        // 추가: 토핑을 붙인 한 판을 그대로 운반하고, 오븐과 자르기 작업대에서도 유지한다.
        private void PlacePizza(Transform parent, Vector3 offset, float scale)
        {
            Transform board = pizzaBoard.transform;
            board.SetParent(parent, false);
            board.SetLocalPositionAndRotation(offset, Quaternion.identity);
            board.localScale = Vector3.one * scale;
            pizzaBoard.SetActive(true);
        }

        // 추가: 표면의 실제 칠해진 영역을 표시하고 같은 데이터로 채점한다.
        public void BeginSauce()
        {
            surfaceMap ??= new PizzaSurface(PizzaSize);
            surfaceMap.ClearSauce();
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap", surfaceMap.Texture);
            properties.SetTexture("_MainTex", surfaceMap.Texture);
            sauceLayer.SetPropertyBlock(properties);
            Paint(sauce, new Color32(255, 242, 211, 255));
            foreach (var topping in toppings) topping.gameObject.SetActive(false);
            foreach (var shred in cheeseShreds)
            {
                shred.gameObject.SetActive(false);
                Paint(shred, new Color32(255, 243, 181, 255));
            }
            pointer.gameObject.SetActive(false);
            sauceBrush.gameObject.SetActive(true);
        }

        public void ReleaseSurface()
        {
            surfaceMap?.Release();
            cakeView.Release();
        }

        public void Brush(Vector2 from, Vector2 to, float radius, bool held)
        {
            sauceBrush.localPosition = new Vector3(to.x, held ? 0.105f : 0.145f, to.y);
            if (!held) return;

            // 프레임 사이에 붓이 멀리 움직여도 선이 끊기지 않게 보간한다.
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / (radius * 0.35f)));
            for (int i = 0; i <= samples; i++)
                surfaceMap.Cover(Vector2.Lerp(from, to, (float)i / samples), radius, true);
            surfaceMap.Upload();
        }

        public void BeginCheese()
        {
            surfaceMap.ResetCoverage();
            pointer.gameObject.SetActive(true);
            Paint(pointer.GetComponent<Renderer>(), new Color32(255, 247, 160, 255));
        }

        public void DropCheese(int index, Vector2 point, float radius)
        {
            surfaceMap.Cover(point, radius, false);
            Transform shred = cheeseShreds[index].transform;
            shred.localPosition = new Vector3(point.x, 0.29f, point.y);
            shred.localScale = new Vector3(0.113f, 0.014f, 0.028f);
            shred.gameObject.SetActive(true);
        }

        public void UpdateCheese(Vector2 point, int dropped, float deltaTime)
        {
            pointer.localPosition = new Vector3(point.x, 0.17f, point.y);
            if (dropped == CheeseCount) pointer.gameObject.SetActive(false);
            for (int i = 0; i < dropped; i++)
            {
                Transform shred = cheeseShreds[i].transform;
                Vector3 position = shred.localPosition;
                position.y = Mathf.MoveTowards(position.y, 0.14f + i * 0.0002f, deltaTime * 1.2f);
                shred.localPosition = position;
            }
        }

        public void HeatPizza(float progress)
        {
            Color gold = new Color32(255, 185, 53, 255);
            Color tint = progress < 1f
                ? Color.Lerp(new Color32(255, 243, 181, 255), gold, progress)
                : Color.Lerp(gold, new Color32(87, 40, 18, 255), (progress - 1f) * 2f);
            float melt = Mathf.Clamp01(progress);
            foreach (var shred in cheeseShreds)
            {
                Paint(shred, tint);
                shred.transform.localScale = Vector3.Lerp(new Vector3(0.113f, 0.014f, 0.028f),
                    new Vector3(0.144f, 0.009f, 0.063f), melt);
            }
            Paint(ovenLamp, progress <= 0.9f ? Color.yellow : progress < 1.1f ? Color.green : Color.red);
        }
    }
}
