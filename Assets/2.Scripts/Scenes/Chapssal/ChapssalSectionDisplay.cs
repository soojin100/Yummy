using System.Collections.Generic;
using Oisiku.Boxes;
using UnityEngine;

namespace Oisiku
{
    // 추가: 기존 떡 모양과 수량이 갱신된 뒤 한정선에만 절단면을 적용한다.
    [DefaultExecutionOrder(210)]
    public sealed class ChapssalSectionDisplay : MonoBehaviour
    {
        private StorePricing pricing;
        private SeolgiCooking cooking;
        private CarryBox[] boxes;
        private DisplaySlot[] shelves;
        private float nextScan;
        private readonly Dictionary<int, ChapssalSectionView> views = new();
        private readonly Dictionary<Renderer, (ChapssalSectionView view, Renderer model, bool hidden)> shown = new();
        private readonly List<Renderer> expired = new();

        internal void Bind(SeolgiCooking owner)
        {
            cooking = owner;
            pricing = FindFirstObjectByType<StorePricing>();
        }

        private void LateUpdate()
        {
            if (!cooking) return;
            Show(cooking.CarriedChapssal, cooking.CarriedChapssalId, true);
            if (!pricing) return;
            if (boxes == null || Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + .25f;
                boxes = FindObjectsByType<CarryBox>(FindObjectsSortMode.None);
                shelves = FindObjectsByType<DisplaySlot>(FindObjectsSortMode.None);
                foreach (var piece in shown.Keys)
                    if (!piece) expired.Add(piece);
                foreach (var piece in expired) shown.Remove(piece);
                expired.Clear();
            }
            foreach (var box in boxes)
            {
                if (!box || !box.isActiveAndEnabled) continue;
                int id = box.Quantity > 0 ? pricing.Recipe(box.itemId)?.ID ?? 0 : 0;
                if (box.single) Show(box.GetComponent<Renderer>(), id);
                else if (box.tray != null)
                    for (int i = 0; i < box.tray.Capacity; i++) Show(box.tray[i], id);
            }
            foreach (var shelf in shelves)
            {
                if (!shelf || shelf.pieces == null) continue;
                int id = pricing.Recipe(shelf.ItemId)?.ID ?? 0;
                foreach (var piece in shelf.pieces) Show(piece, id);
            }
        }

        private void Show(Renderer piece, int id, bool hand = false)
        {
            if (!piece) return;
            ChapssalSectionView target = null;
            // 추가: 조각 케이크도 운반 중, 쟁반, 진열대에서 실제 수량에 맞춰 표시한다.
            if ((id == 1008 || id == 1009 || id == 1010) && piece.enabled)
            {
                int key = hand ? -id : id;
                if (!views.TryGetValue(key, out target))
                    views[key] = target = id == 1010
                        ? new ChapssalSectionView(hand)
                        : new ChapssalSectionView(id == 1008, hand);
            }
            if (shown.TryGetValue(piece, out var old))
            {
                if (target == old.view && old.model) return;
                Restore(piece, old.model, old.hidden);
                shown.Remove(piece);
            }
            if (target == null) return;
            shown[piece] = (target, target.Create(piece), piece.forceRenderingOff);
            piece.forceRenderingOff = true;
        }

        private static void Restore(Renderer piece, Renderer model, bool hidden)
        {
            piece.forceRenderingOff = hidden;
            if (!model) return;
            model.enabled = false;
            Destroy(model.gameObject);
        }

        private void OnDisable()
        {
            foreach (var entry in shown)
                if (entry.Key) Restore(entry.Key, entry.Value.model, entry.Value.hidden);
            shown.Clear();
            foreach (var view in views.Values) view.Release();
            views.Clear();
            boxes = null;
        }
    }

    // 추가: 완성품과 찌기 전 반죽이 같은 운반 모델을 쓰므로 완료 상태를 함께 확인한다.
    public sealed partial class SeolgiCooking
    {
        private void Start() => gameObject.AddComponent<ChapssalSectionDisplay>().Bind(this);
        internal Renderer CarriedChapssal => stage.SteamedCake;
        internal int CarriedChapssalId => !HasBatch && !IsCooking && stage.HoldingSteamedTray
            ? recipeInProgress?.ID ?? 0 : 0;
    }

    public sealed partial class SeolgiStage
    {
        internal Renderer SteamedCake => carriedFood[1];
        internal bool HoldingSteamedTray => carriedItems[2].activeSelf;
    }
}
