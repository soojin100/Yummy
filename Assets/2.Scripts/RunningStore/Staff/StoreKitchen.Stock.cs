using UnityEngine;
using Row = Oisiku.RiceIngredientTable.Row;
using Recipe = Oisiku.RiceCakeTable.Row;

namespace Oisiku.Boxes
{
    public sealed partial class StoreKitchen
    {
        internal IngredientContainer AttachShelf(DisplaySlot display)
        {
            if (display.ingredients) return display.ingredients;
            var shelf = display.GetComponent<IngredientContainer>();
            if (!shelf) shelf = display.gameObject.AddComponent<IngredientContainer>();
            shelf.Bind(this);
            containers.Add(shelf);
            return display.ingredients = shelf;
        }

        internal IngredientContainer Fill(CarryBox box, Row row)
        {
            var container = box.gameObject.AddComponent<IngredientContainer>();
            container.Bind(this,box,row);
            containers.Add(container);
            return container;
        }

        internal Transform Model(Row row, Transform parent)
        {
            var instance = Instantiate(models[row.ID],parent,false);
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return instance.transform;
        }

        void Consume(int id, int grams)
        {
            foreach (var shelf in containers)
            {
                if (!shelf || !shelf.IsShelf || shelf.Item?.ID != id) continue;
                grams = shelf.Consume(grams);
                if (grams == 0) return;
            }
            Debug.LogError($"재고 불일치 {id} · {grams}g");
        }

        internal void Spoiled(Row row, int grams)
        {
            int loss = Mathf.RoundToInt(row.PricePerKg * grams / 1000f);
            counter.waste.Spoil(loss);
            input.Say(row.Name+" 변질 · 자동 폐기 · 보관 온도를 확인하세요");
        }

        void AgeStock()
        {
            if (counter.day.Phase == DayPhase.Report) return;
            for (int i = containers.Count - 1; i >= 0; --i)
            {
                if (!containers[i]) containers.RemoveAt(i);
                else containers[i].Age(Time.deltaTime);
            }
        }

        internal CarryBox EmptyTray(Vector3 position)
        {
            var tray = supplies.CreateCrate("쟁반",position,Color.white,false);
            tray.SetContents(Product(Current),Current.Name,BoxKind.Food,BoxStorage.Normal,BoxGrade.B,0);
            tray.tray = new CakeTray(tray,counter.pricing,supplies.carton,24);
            return tray;
        }

        internal void FillTray(Recipe recipe, BoxGrade grade, CarryBox result)
        {
            var storage = recipe.MachineType == RiceCakeTable.Machine.Juicer ?
                BoxStorage.Refrigerated : BoxStorage.Normal;
            result.SetContents(Product(recipe), recipe.Name, BoxKind.Food, storage, grade, recipe.ProductionCount);
        }
    }
}
