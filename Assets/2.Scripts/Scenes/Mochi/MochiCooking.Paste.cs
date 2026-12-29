using TMPro;
using UnityEngine;

namespace Oisiku
{
    public sealed partial class MochiCooking
    {
        private enum Phase { PickPot, PlacePot, Add, Pour, Simmer, Collect, Restore }
        private Phase phase;
        private int ingredientIndex;
        private float heat;
        private float stirred;
        private float spoonAngle;
        private bool heating;

        public void BeginPaste(TextMeshProUGUI title, TextMeshProUGUI liveRating)
        {
            guide = title;
            rating = liveRating;
            ShowStoveHint(false);
            rackPosition = pot.localPosition;
            ingredientIndex = 0;
            phase = Phase.PickPot;
            guide.text = "팥앙금   ·   뒤쪽 냄비를 클릭해 화구에 올리세요";
            rating.text = "찐 반죽 준비 완료";
        }

        public bool TickPaste(float dt, Vector2 pointer, bool clicked, bool held, out int score)
        {
            score = 0;
            elapsed += dt;
            switch (phase)
            {
                case Phase.PickPot:
                case Phase.Collect:
                    bool restoring = phase == Phase.Collect;
                    if (!clicked || !Picked(pot, pointer)) break;
                    phase = restoring ? Phase.Restore : Phase.PlacePot;
                    elapsed = 0;
                    guide.text = restoring ? "앙금 담는 중" : "냄비 올리는 중";
                    break;
                case Phase.PlacePot:
                    if (!MovePot(false)) break;
                    for (int i = 0; i < ingredients.Length; i++)
                    {
                        Transform item = ingredients[i];
                        item.SetParent(ingredientSlots[i], false);
                        item.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        item.localScale = Vector3.one;
                        item.gameObject.SetActive(true);
                    }
                    AskForIngredient();
                    break;
                case Phase.Add:
                    if (!clicked || !Picked(ingredients[ingredientIndex], pointer)) break;
                    elapsed = 0;
                    phase = Phase.Pour;
                    break;
                case Phase.Pour:
                    Pour();
                    break;
                case Phase.Simmer:
                    Simmer(dt, pointer, held);
                    break;
                case Phase.Restore:
                    if (!MovePot(true)) break;
                    score = Mathf.Clamp(Mathf.RoundToInt(4 * stirred / recipe.PasteSeconds), 0, 4);
                    carriedPaste.SetActive(true);
                    ResetStove();
                    return true;
            }
            return false;
        }

        // 받침과 화구의 위치는 가스레인지 작업대의 자식 Transform으로 조정한다.
        private bool MovePot(bool reverse)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / 0.55f);
            float lift = Mathf.Sin(Mathf.PI * t) * 0.15f;
            Vector3 target = pot.parent.InverseTransformPoint(burner.position);
            pot.localPosition = Vector3.Lerp(rackPosition, target, reverse ? 1 - t : t) + Vector3.up * lift;
            return t >= 1;
        }

        private void AskForIngredient()
        {
            phase = Phase.Add;
            guide.text = ingredientIndex == 0 ? "왼쪽 팥을 클릭해 냄비에 넣으세요" : "오른쪽 설탕을 클릭해 넣으세요";
            rating.text = $"앙금 재료   {ingredientIndex} / 2";
        }

        private void Pour()
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / 0.65f);
            Transform item = ingredients[ingredientIndex];
            item.position = Vector3.Lerp(item.parent.position, pot.position + Vector3.up * 0.2f, t)
                + Vector3.up * (0.25f * Mathf.Sin(Mathf.PI * t));
            item.localRotation = Quaternion.Euler(0, 0, (ingredientIndex == 0 ? -135 : 135) * t);
            item.localScale = Vector3.one * (1 - Mathf.InverseLerp(0.65f, 1, t));
            if (t < 1) return;

            item.gameObject.SetActive(false);
            beans.gameObject.SetActive(true);
            ingredientIndex++;
            if (ingredientIndex < ingredients.Length)
            {
                AskForIngredient();
                return;
            }

            phase = Phase.Simmer;
            heating = false;
            heat = 0.5f;
            stirred = spoonAngle = 0;
            spoon.gameObject.SetActive(true);
            paste.gameObject.SetActive(true);
            guide.text = "왼쪽 버튼으로 불 조절   ·   35~75%를 유지하며 냄비 안을 원으로 저으세요";
            rating.text = "누르면 가열   ·   놓으면 식히기";
        }

        private void Simmer(float dt, Vector2 pointer, bool held)
        {
            if (!heating)
            {
                if (!held) return;
                heating = true;
                elapsed = 0;
                flame.gameObject.SetActive(true);
            }

            heat = Mathf.Clamp01(heat + (held ? 0.46f : -0.34f) * dt);
            flame.localScale = new Vector3(1, 0.2f + heat, 1);
            bool warm = heat >= 0.35f && heat <= 0.75f;
            bool stirring = Stir(pointer, dt);
            if (warm && stirring) stirred += dt;

            float progress = Mathf.Clamp01(elapsed / recipe.PasteSeconds);
            beans.localScale = Vector3.one * (1 - progress);
            paste.localScale = new Vector3(0.42f, 0.008f + progress * 0.024f, 0.42f);
            string hint = heat < 0.35f ? "가열하세요" : !warm ? "버튼을 놓으세요" : stirring ? "좋아요!" : "저어 주세요";
            rating.text = $"열기 {heat:P0}   ·   {hint}   ·   {progress:P0}";
            if (progress < 1) return;

            flame.gameObject.SetActive(false);
            spoon.gameObject.SetActive(false);
            phase = Phase.Collect;
            guide.text = "냄비를 클릭해 완성된 앙금을 담으세요";
            rating.text = "팥앙금 완성";
        }

        private bool Stir(Vector2 pointer, float dt)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            Plane surface = new Plane(pot.up, paste.position);
            if (!surface.Raycast(ray, out float distance)) return false;
            Vector3 offset = pot.InverseTransformPoint(ray.GetPoint(distance));
            float radius = new Vector2(offset.x, offset.z).magnitude;
            if (radius < 0.035f || radius > 0.26f) return false;
            float angle = Mathf.Atan2(offset.z, offset.x);
            float change = Mathf.Abs(Mathf.DeltaAngle(spoonAngle, angle * Mathf.Rad2Deg));
            spoonAngle = angle * Mathf.Rad2Deg;
            spoon.localPosition = new Vector3(Mathf.Cos(angle) * 0.13f, 0.21f, Mathf.Sin(angle) * 0.13f);
            return change > 45 * dt;
        }
    }
}
