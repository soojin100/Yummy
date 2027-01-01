using System.Collections.Generic;
using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiStage
    {
        // 추가: 작업대의 꽃과 각 조각에 놓은 꽃을 구분해 관리한다.
        private const float FlowerRadius = 0.035f;
        private readonly List<Transform> placedFlowers = new List<Transform>();
        // 추가: 운반용 꽃은 다음 조리 전에 작업대 꽃과 함께 정리한다.
        private readonly List<Transform> carriedFlowers = new List<Transform>();
        private Transform flowerSource;
        private Transform draggedFlower;

        public void BeginFlowers()
        {
            Transform cake = slab.transform;
            flowerSource = new GameObject("Flower").transform;
            flowerSource.SetPositionAndRotation(cake.position + cake.right * 0.51f
                + cake.up * 0.04f, cake.rotation);
            flowerSource.SetParent(pieces[0].parent, true);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 2f / 5f;
                AddFlowerPart(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.019f,
                    0.032f, new Color(1f, 0.38f, 0.56f));
            }
            AddFlowerPart(Vector3.up * 0.005f, 0.022f, new Color(1f, 0.76f, 0.16f));
        }

        private void AddFlowerPart(Vector3 offset, float diameter, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(flowerSource, false);
            part.transform.localPosition = offset + Vector3.up * 0.005f;
            part.transform.localScale = new Vector3(diameter, 0.01f, diameter);
            Renderer surface = part.GetComponent<Renderer>();
            surface.sharedMaterial = slab.GetComponent<Renderer>().sharedMaterial;
            Paint(surface, color);
        }

        // 추가: 조각 사이의 틈과 윗면 밖에 놓은 꽃은 취소한다.
        public void DragFlower(Vector2 pointer, bool clicked, bool held)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            Plane plane = new Plane(flowerSource.up, flowerSource.position);
            if (!plane.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            if (clicked && !draggedFlower && Vector3.Distance(point, flowerSource.position) <= FlowerRadius)
                draggedFlower = Object.Instantiate(flowerSource, flowerSource.parent);
            if (!draggedFlower) return;
            draggedFlower.position = point;
            if (held) return;

            foreach (Transform piece in pieces)
            {
                if (!piece || !piece.gameObject.activeInHierarchy) continue;
                Plane top = new Plane(piece.up, piece.TransformPoint(Vector3.up * 0.5f));
                if (!top.Raycast(ray, out float hit)) continue;
                Vector3 local = piece.InverseTransformPoint(ray.GetPoint(hit));
                if (Mathf.Abs(local.x) > 0.5f || Mathf.Abs(local.z) > 0.5f) continue;
                draggedFlower.position = ray.GetPoint(hit);
                draggedFlower.SetParent(piece, true);
                placedFlowers.Add(draggedFlower);
                draggedFlower = null;
                return;
            }
            Object.Destroy(draggedFlower.gameObject);
            draggedFlower = null;
        }

        public void EndFlowers()
        {
            // 추가: 작업대는 위쪽 행부터, 운반 쟁반은 아래쪽 행부터 시작한다.
            const int columns = 6;
            const int rows = 4;
            foreach (Transform flower in placedFlowers)
            {
                int index = System.Array.IndexOf(pieces, flower.parent);
                if (index < 0 || index >= columns * rows) continue;
                int trayIndex = (rows - 1 - index / columns) * columns + index % columns;
                Transform target = carriedFood[2 + trayIndex].transform;
                Transform copy = Object.Instantiate(flower, target, false);
                copy.localPosition = flower.localPosition;
                copy.gameObject.layer = target.gameObject.layer;
                foreach (Transform part in copy)
                {
                    part.gameObject.layer = target.gameObject.layer;
                    Paint(part.GetComponent<Renderer>(), part.localPosition.y > 0.005f
                        ? new Color(1f, 0.76f, 0.16f) : new Color(1f, 0.38f, 0.56f));
                }
                carriedFlowers.Add(copy);
            }
            RemoveFlowerSource();
        }

        private void RemoveFlowerSource()
        {
            if (flowerSource) Object.Destroy(flowerSource.gameObject);
            if (draggedFlower) Object.Destroy(draggedFlower.gameObject);
            flowerSource = draggedFlower = null;
        }

        public void ClearFlowers()
        {
            RemoveFlowerSource();
            foreach (Transform flower in carriedFlowers)
                if (flower) Object.Destroy(flower.gameObject);
            carriedFlowers.Clear();
            foreach (Transform flower in placedFlowers)
                if (flower) Object.Destroy(flower.gameObject);
            placedFlowers.Clear();
        }
    }
}
