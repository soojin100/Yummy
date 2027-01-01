using System.Collections.Generic;
using Oisiku.Boxes;
using UnityEngine;

namespace Oisiku
{
    // 추가: 매장의 재고와 이동 처리는 그대로 두고, 상품이 바뀐 조각의 메시만 교체한다.
    [DefaultExecutionOrder(200)]
    public sealed class ChapssalDisplay : MonoBehaviour
    {
        [SerializeField] private StorePricing pricing;
        [SerializeField] private Mesh roundMesh;
        [SerializeField] private Transform previewTray;


        private CarryBox[] boxes;
        private DisplaySlot[] shelves;
        private float nextScan;
        private readonly Dictionary<Component, string> products = new();
        private readonly Dictionary<Renderer, Mesh> previousMeshes = new();
        private readonly List<Component> removed = new();

        private void Start()
        {
            // 프리팹화(2fd01d9) 때 씬 참조가 끊겨 pricing이 null이 될 수 있다.
            // 프리팹 에셋은 씬 참조를 담을 수 없으므로 런타임에 보강한다.
            if (!pricing) pricing = FindFirstObjectByType<StorePricing>();
            if (!pricing)
            {
                Debug.LogWarning("찹쌀떡 진열에 필요한 StorePricing을 찾지 못해 비활성화합니다.", this);
                enabled = false;
                return;
            }
            previewTray.gameObject.SetActive(false);
        }

        private static bool IsChapssal(RiceCakeTable.Row recipe)
        {
            var steps = recipe?.Steps;
            return steps != null && steps.Length > 0 &&
                   steps[steps.Length - 1] == SeolgiCooking.Step.ShapeRiceCake;
        }

        private void LateUpdate()
        {
            if (boxes == null || Time.unscaledTime >= nextScan)
            {
                CollectDisplays();
                nextScan = Time.unscaledTime + 0.25f;
            }

            foreach (var box in boxes)
            {
                if (!box || (box.tray == null && !box.single)) continue;
                string product = box.Quantity > 0 ? box.itemId : null;
                if (!Changed(box, product)) continue;
                bool round = IsChapssal(pricing.Recipe(product));
                if (box.single)
                {
                    SetShape(box.GetComponent<Renderer>(), round);
                    continue;
                }
                for (int i = 0; i < box.tray.Capacity; i++)
                    SetShape(box.tray[i], round);
            }

            foreach (var shelf in shelves)
            {
                if (!shelf || shelf.pieces == null || !Changed(shelf, shelf.ItemId)) continue;
                bool round = IsChapssal(pricing.Recipe(shelf.ItemId));
                foreach (var piece in shelf.pieces) SetShape(piece, round);
            }
        }

        private bool Changed(Component owner, string product)
        {
            if (products.TryGetValue(owner, out var previous) && previous == product) return false;
            products[owner] = product;
            return true;
        }

        // 새로 만들어진 쟁반과 구매한 진열대, 계산대로 이동한 손님 주문을 함께 확인한다.
        private void CollectDisplays()
        {
            boxes = FindObjectsByType<CarryBox>(FindObjectsSortMode.None);
            shelves = FindObjectsByType<DisplaySlot>(FindObjectsSortMode.None);
            foreach (var piece in FindObjectsByType<CheckoutPiece>(FindObjectsSortMode.None))
            {
                if (!piece.tray || products.ContainsKey(piece)) continue;
                // 추가: 주문 정보는 매장 손님 컨트롤러에서 조회한다.
                var customer = piece.tray.GetComponent<Oisiku.Boxes.CustomerController>();
                var order = customer ? customer.Order : null;
                if (order == null || !order.shelf) continue;
                products[piece] = order.shelf.ItemId;
                if (IsChapssal(pricing.Recipe(order.shelf.ItemId)))
                    SetShape(piece.GetComponent<Renderer>(), true);
            }

            foreach (var owner in products.Keys)
                if (!owner) removed.Add(owner);
            foreach (var owner in removed) products.Remove(owner);
            removed.Clear();

            foreach (var piece in previousMeshes.Keys)
                if (!piece) removed.Add(piece);
            foreach (var piece in removed) previousMeshes.Remove((Renderer)piece);
            removed.Clear();
        }

        private void SetShape(Renderer piece, bool round)
        {
            if (!piece) return;
            if (round)
            {
                var filter = piece.GetComponent<MeshFilter>();
                if (!filter || filter.sharedMesh == roundMesh) return;
                previousMeshes[piece] = filter.sharedMesh;
                filter.sharedMesh = roundMesh;
            }
            else if (previousMeshes.Remove(piece, out var original))
            {
                // 무지개설기가 이미 자기 메시를 적용했다면 덮어쓰지 않는다.
                var filter = piece.GetComponent<MeshFilter>();
                if (filter.sharedMesh == roundMesh) filter.sharedMesh = original;
            }
        }

        private void OnDisable()
        {
            foreach (var pair in previousMeshes)
            {
                if (!pair.Key) continue;
                var filter = pair.Key.GetComponent<MeshFilter>();
                if (filter.sharedMesh == roundMesh) filter.sharedMesh = pair.Value;
            }
            previousMeshes.Clear();
            products.Clear();
            boxes = null;
        }
    }
}
