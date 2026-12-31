using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiStage
    {
        public void SetSteaming(bool active)
        {
            doughTray.gameObject.SetActive(false);
            steamLid.SetActive(active);
            if (!active)
            {
                HidePiles();
                steamerFront.SetActive(true);
            }
        }

        private void HidePiles()
        {
            foreach (var pile in piles) pile.gameObject.SetActive(false);
            foreach (var pile in upperPiles) pile.gameObject.SetActive(false);
        }

        public void Mix(Vector2 offset, float progress, float movement)
        {
            Vector2 point = Vector2.ClampMagnitude(offset, 1.16f);
            spatula.localPosition = new Vector3(point.x * 0.27f, 0.14f, point.y * 0.27f);
            spatula.localRotation = Quaternion.Euler(14f * point.y, 0f, -20f * point.x);
            spin += movement;
            flourSwirl.localRotation = Quaternion.Euler(0f, spin, 0f);
            flourClumps.localScale = Vector3.one * (1f - progress);
        }

        public int NearestBin(float horizontal)
        {
            float x = horizontal * 0.33f;
            int nearest = 0;
            for (int i = 1; i < piles.Length; i++)
            {
                if (Mathf.Abs(piles[i].localPosition.x - x) < Mathf.Abs(piles[nearest].localPosition.x - x))
                    nearest = i;
            }
            return nearest;
        }

        // 추가: 조리와 진열에 같은 층 순서와 색상을 사용한다.
        public void SetRecipe(RiceCakeTable.Row menu)
        {
            recipe = menu;
            layer = 0;
            HidePiles();
            foreach (var portion in doughPortions) portion.transform.parent.gameObject.SetActive(false);
        }

        public void ApplyLayers(Renderer piece, RiceCakeTable.Row menu) => cakeView.Apply(piece, menu, pieces[0]);

        private void MoveDoughTray(Transform anchor)
        {
            doughTray.SetParent(anchor, false);
            doughTray.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            doughTray.localScale = Vector3.one;
            doughTray.gameObject.SetActive(true);
        }

        public void StoreDough(int index)
        {
            var portion = doughPortions[index];
            Paint(portion, recipe.Doughs[index].Tint);
            portion.transform.parent.gameObject.SetActive(true);
        }

        public void PrepareDough(SeolgiCooking.Step step, int index)
        {
            layer = index;
            Color tint = recipe.Doughs[index].Tint;
            if (step == SeolgiCooking.Step.MixFlour)
            {
                MoveDoughTray(doughRest);
                foreach (var surface in flourSurfaces) Paint(surface, tint);
                return;
            }

            MoveDoughTray(steamerRest);
            Paint(scoopContents.GetComponent<Renderer>(), tint);
            Paint(stream.GetComponent<Renderer>(), tint);
            for (int bin = 0; bin < piles.Length; bin++)
            {
                Transform pile = PileAt(index, bin);
                Paint(pile.GetComponent<Renderer>(), tint);
                pile.gameObject.SetActive(true);
            }
        }

        // 추가: 다음 층에 해당하는 그릇을 골라야 국자에 반죽이 담긴다.
        public void WaitForDough() => ladle.gameObject.SetActive(false);

        public bool PickDough(Vector2 screen, int index)
        {
            Ray ray = view.ScreenPointToRay(screen);
            var portion = doughPortions[index];
            var dish = portion.transform.parent.GetComponentInChildren<Renderer>();
            if (!portion.bounds.IntersectRay(ray) && !dish.bounds.IntersectRay(ray)) return false;
            portion.transform.parent.gameObject.SetActive(false);
            ladle.gameObject.SetActive(true);
            return true;
        }

        private Transform PileAt(int level, int bin) =>
            level == 0 ? piles[bin] : upperPiles[(level - 1) * piles.Length + bin];

        // 같은 칸에 이미 담긴 높이에서 다음 층을 시작한다.
        private void FillBin(int bin, float amount)
        {
            float bottom = 0f;
            for (int i = 0; i < layer; i++)
                bottom += PileAt(i, bin).localScale.y;
            Transform pile = PileAt(layer, bin);
            float thickness = amount * 0.32f / (recipe.IsLayered ? recipe.Doughs.Length : 1);
            Raise(pile, thickness);
            pile.localPosition += Vector3.up * bottom;
            pile.gameObject.SetActive(amount > 0f);
        }

        public void Pour(float horizontal, float[] portions, bool pouring, float used)
        {
            int bin = NearestBin(horizontal);
            scoopContents.localScale = new Vector3(0.188f, 0.075f, 0.188f) * Mathf.Sqrt(1f - used);
            for (int i = 0; i < piles.Length; i++)
                FillBin(i, portions[i]);

            float x = Mathf.Clamp(horizontal, -1f, 1f) * 0.33f;
            ladle.localPosition = new Vector3(x, 0.43f, 0.1f);
            ladle.localRotation = Quaternion.Euler(pouring ? -54f : 0f, 0f, 0f);
            stream.gameObject.SetActive(pouring);
            if (!pouring) return;

            Vector3 start = ladle.localPosition + new Vector3(0f, -0.06f, -0.07f);
            Transform activePile = PileAt(layer, bin);
            Vector3 end = activePile.localPosition + Vector3.up * (activePile.localScale.y * 0.5f);
            stream.localPosition = (start + end) * 0.5f;
            stream.localRotation = Quaternion.FromToRotation(Vector3.up, start - end);
            stream.localScale = new Vector3(0.036f, Vector3.Distance(start, end) * 0.5f, 0.036f);
        }
    }
}
