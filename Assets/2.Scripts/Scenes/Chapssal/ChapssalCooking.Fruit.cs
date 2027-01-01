using UnityEngine;

namespace Oisiku
{
    public sealed partial class ChapssalCooking
    {
        // 추가: 한정선은 재료 그릇에서 과일 한 개만 떼어 빚기 판에 놓는다.
        private Transform shapingFruit;
        private bool draggingFruit;
        private float fruitRadius;
        private Vector3 fruitGrabOffset;
        private bool fruitPlaced;
        private bool pullingDough;
        private Vector2 pullStart;
        private Vector2 pullTarget;
        public bool IsFruitShaping => shapingFruit != null;
        private Vector3 FruitStart => new Vector3(0.36f, fruitRadius, 0);

        private void BeginFruit()
        {
            ClearFruit();
            if (!UsesYogurt) return;

            bool strawberry = recipe.ID == 1008;
            string prefab = strawberry ? "FreshStrawberry" : "ShineMuscat";
            Transform bowl = Resources.Load<GameObject>("Ingredients/" + prefab).transform;
            Transform first = bowl.Find(strawberry ? "Strawberry" : "Grape");
            shapingFruit = new GameObject(prefab).transform;
            shapingFruit.SetParent(board, false);
            fruitRadius = strawberry ? 0.055f : 0.05f;
            shapingFruit.localScale = Vector3.one * (strawberry ? 0.82f : 1.65f);
            shapingFruit.localPosition = FruitStart;
            for (int i = first.GetSiblingIndex(); i < bowl.childCount; i++)
            {
                Transform source = bowl.GetChild(i);
                if (source != first && source.name == first.name) break;
                Transform part = Object.Instantiate(source, shapingFruit, false);
                part.localPosition -= first.localPosition;
                part.gameObject.layer = dough.gameObject.layer;
            }
            ring.gameObject.SetActive(false);
            guide.text = strawberry ? "딸기를 요거트 크림 위에 올려 주세요" : "샤인머스켓을 요거트 크림 위에 올려 주세요";
            rating.text = "오른쪽 과일을 가운데로 드래그";
        }

        // 추가: 놓는 순간 포인터가 크림에서 벗어나면 원래 자리로 돌려보낸다.
        private bool PlaceFruit(Vector2 pointer, bool clicked, bool held)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            Plane plane = new Plane(board.up, board.TransformPoint(FruitStart));
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 point = board.InverseTransformPoint(ray.GetPoint(distance));
            if (clicked && Picked(shapingFruit, pointer))
            {
                draggingFruit = true;
                fruitGrabOffset = FruitStart - point;
            }
            if (!draggingFruit) return false;
            shapingFruit.localPosition = point + fruitGrabOffset;
            if (held) return false;
            draggingFruit = false;
            if (!Picked(filling, pointer))
            {
                shapingFruit.localPosition = FruitStart;
                return false;
            }
            CoverFruit(0);
            return true;
        }

        private void CoverFruit(float progress)
        {
            float height = filling.localScale.y * 0.5f + fruitRadius;
            shapingFruit.localPosition = filling.localPosition + Vector3.up * Mathf.Lerp(height, 0, progress);
        }

        // 추가: 반죽 가장자리를 잡아 과일 중심으로 끌면 이동 거리에 따라 감싼다.
        public bool DragFruitChapssal(Vector2 pointer, bool clicked, bool held)
        {
            // 추가: 단면을 확인한 뒤 클릭하면 빚기를 완료한다.
            if (leftHalf) return ShowCrossSection(clicked);
            if (!fruitPlaced)
            {
                if (PlaceFruit(pointer, clicked, held))
                {
                    fruitPlaced = true;
                    guide.text = "찹쌀떡으로 과일 감싸기";
                    rating.text = "반죽 가장자리를 잡고 과일 가운데까지 드래그";
                }
                return false;
            }

            if (clicked && Picked(dough, pointer) && !Picked(shapingFruit, pointer))
            {
                Plane surface = new Plane(board.up, dough.position);
                Ray ray = view.ScreenPointToRay(pointer);
                if (!surface.Raycast(ray, out float distance)) return false;
                Vector3 local = dough.InverseTransformPoint(ray.GetPoint(distance));
                float radius = new Vector2(local.x, local.z).magnitude;
                if (radius < 0.30f || radius > 0.55f) return false;
                pullStart = pointer;
                pullTarget = view.WorldToScreenPoint(shapingFruit.position);
                pullingDough = true;
            }
            if (!pullingDough) return false;

            float length = Mathf.Max(1f, Vector2.Distance(pullStart, pullTarget));
            float remaining = Vector2.Distance(pointer, pullTarget) / length;
            bool finished = remaining <= 0.25f;
            float progress = held || finished ? Mathf.Clamp01((1f - remaining) / 0.75f) : 0f;
            UpdateShape(progress);
            CoverFruit(progress);
            face.SetActive(finished);
            if (finished || !held) pullingDough = false;
            if (finished) SplitChapssal();
            return false;
        }

        private void ClearFruit()
        {
            ClearHalves();
            if (shapingFruit) Object.Destroy(shapingFruit.gameObject);
            shapingFruit = null;
            draggingFruit = false;
            fruitPlaced = pullingDough = false;
        }
    }
}
