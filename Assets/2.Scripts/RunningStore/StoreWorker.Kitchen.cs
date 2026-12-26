using UnityEngine;
using UnityEngine.AI;
using Recipe = RainbowBridge.RiceCakeTable.Row;

namespace Oisiku.Boxes
{
    public sealed partial class StoreWorker
    {
        IngredientContainer source, destination;
        Recipe batch;
        int stage;
        StoreKitchen Kitchen => Desk.kitchen;

        void ReleaseKitchenJob()
        {
            if (source && source.worker == this)
            {
                source.worker = null;
                // Stand jobs are returned by Recall. Interrupted floor deliveries stay recoverable.
                if (!stand && bag && bag.Held && bag.Held == source.Crate)
                {
                    var crate = bag.Held;
                    bag.RemoveHeld(crate);
                    crate.Release(transform.position + Vector3.up*.45f, Quaternion.identity, Vector3.zero);
                }
            }
            if (destination && destination.worker == this) destination.worker = null;
            source = destination = null;
            batch = null;
        }

        bool Approach(Transform target, Step action)
        {
            var point = target.position;
            point.y = 0;
            // Sampling directly inside a counter can select an isolated worktop.
            // Try floor approaches on all sides and require a complete path.
            for (int ring = 0; ring < 3; ring++)
            {
                int samples = ring == 0 ? 1 : 8;
                for (int n = 0; n < samples; n++)
                {
                    var offset = Quaternion.Euler(0, n*45, 0) * Vector3.forward * (.75f*ring);
                    if (NavMesh.SamplePosition(point + offset, out var hit, .55f, NavMesh.AllAreas) &&
                        Mathf.Abs(hit.position.y) < .3f && Go(hit.position, action)) return true;
                }
            }
            return false;
        }

        void FaceWork(Transform target)
        {
            var dir = target.position - transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(dir);
        }

        IngredientContainer StorageFor(IngredientContainer crate)
        {
            IngredientContainer best = null;
            int score = -1;
            foreach (var bin in Kitchen.Containers)
            {
                if (!bin || !bin.isActiveAndEnabled || bin.worker || !bin.CanStock(crate.Item)) continue;
                // Keep sales counters free while the kitchen has matching storage.
                int priority = (bin.GetComponent<DisplaySlot>() ? 0 : 2) + (bin.Count > 0 ? 1 : 0);
                if (priority <= score) continue;
                best = bin;
                score = priority;
            }
            return best;
        }

        void FindIngredients()
        {
            int best = -1;
            foreach (var crate in Kitchen.Containers)
            {
                if (!crate || !crate.isActiveAndEnabled || crate.worker || crate.Count == 0) continue;
                var box = crate.Crate;
                if (!box || box.Owner || (box.Stand && box.Stand.reservedBy) || box.transform.position.y > 2) continue;
                var bin = StorageFor(crate);
                if (!bin) continue;
                int priority = (crate.Item.Storage > 0 ? 4 : 0) +
                    (Kitchen.Current.GramsPerTray.ContainsKey(crate.Item.ID) ? 2 : 0) + (box.Stand ? 0 : 1);
                if (priority <= best) continue;
                source = crate;
                destination = bin;
                best = priority;
            }
            if (!source) return;
            stand = source.Crate.Stand;
            if (!(stand ? Go(Pickup(stand), Step.GetRaw) : Approach(source.transform, Step.GetRaw)))
            {
                Recall();
                return;
            }
            if (stand) stand.reservedBy = bag;
            source.worker = destination.worker = this;
            Status = source.Item.Name + " 수령 중";
        }

        void StockIngredients()
        {
            if (!source || !destination) { Recall(); return; }
            if (step == Step.GetRaw)
            {
                var crate = source.Crate;
                if (!crate || crate.Stand != stand || source.Count == 0 ||
                    Vector3.Distance(transform.position, crate.transform.position) > 2.3f ||
                    !bag.TryPickUp(crate)) { Recall(); return; }
                source.Open();
                Status = source.Item.Name + " 운반 중";
                if (!Approach(destination.transform, Step.StockRaw)) Recall();
                return;
            }
            FaceWork(destination.transform);
            if (destination.Transfer(source, false))
            {
                Status = source.Item.Name + " 적재 중";
                credit();
                next = Time.time + .28f;
                return;
            }
            if (source.Count == 0)
            {
                var empty = source.Crate;
                if (bag.RemoveHeld(empty)) empty.DisposeBox();
            }
            else
            {
                // Continue from a full bin without taking a partly filled carton back across the shop.
                destination.worker = null;
                destination = StorageFor(source);
                if (destination && Approach(destination.transform, Step.StockRaw))
                {
                    destination.worker = this;
                    return;
                }
                if (stand && Go(Pickup(stand), Step.Return)) return;
            }
            Recall();
        }

        void FindBatch()
        {
            if (!Kitchen || !Desk.open) { Status = "요리 대기"; return; }
            var recipe = Kitchen.Current;
            foreach (var item in recipe.GramsPerTray)
                if (Kitchen.Pantry.GetGrams(item.Key) < item.Value)
                {
                    Status = recipe.Name + " 재료 대기";
                    return;
                }
            foreach (var rack in FindObjectsByType<BoxStand>(FindObjectsSortMode.None))
            {
                if (rack.gameObject.scene != gameObject.scene || rack.reservedBy || !rack.anchor) continue;
                var box = rack.Occupant;
                if (box && (box.tray == null || box.Quantity != 0 || box.tray.Capacity != recipe.ProductionCount)) continue;
                stand = rack;
                stand.reservedBy = bag;
                batch = recipe;
                stage = 0;
                StartStage();
                return;
            }
            Status = "빈 거치대 대기";
        }

        void StartStage()
        {
            int index = StoreKitchen.Station(batch.Steps[stage]);
            Status = batch.Name + " · " + Kitchen.StationName(index);
            if (!Approach(Kitchen.stations[index], Step.Cook)) Recall();
        }

        void Cook()
        {
            if (!stand || stand.reservedBy != bag || !Desk.open) { Recall(); return; }
            if (step == Step.Cook)
            {
                int index = StoreKitchen.Station(batch.Steps[stage]);
                FaceWork(Kitchen.stations[index]);
                step = Step.FinishCook;
                float duration = batch.Steps[stage] switch
                {
                    RainbowBridge.SeolgiCooking.Step.FillSteamer => batch.SteamTime,
                    RainbowBridge.SeolgiCooking.Step.Bake => batch.BakeTime,
                    _ => 3f
                };
                next = Time.time + Mathf.Max(1, duration);
                return;
            }
            if (++stage < batch.Steps.Length) { StartStage(); return; }
            // Commit only at completion. A cancelled job or a competing cook never consumes a partial BOM.
            if (!Kitchen.Pantry.TryConsumeTray(batch, out var shortage))
            {
                Status = shortage;
                Recall();
                return;
            }
            var result = Kitchen.MakeTray(batch, BoxGrade.A, transform.position, stand.Occupant);
            credit();
            Status = batch.Name + " 완성 · 운반 중";
            if (!bag.TryPickUp(result) || !Go(Pickup(stand), Step.Return)) Recall();
        }
    }
}
