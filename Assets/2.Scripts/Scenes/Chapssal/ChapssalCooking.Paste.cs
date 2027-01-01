using TMPro;
using UnityEngine;

namespace Oisiku
{
    public sealed partial class ChapssalCooking
    {
        private enum Phase { PickPot, PlacePot, Add, Pour, Simmer, Collect, Restore }
        private Phase phase;
        private int ingredientIndex;
        private float heat;
        private float stirred;
        private float spoonAngle;
        private bool heating;

        // 추가: 냄비, 운반용 속, 빚기 판에 같은 크림색을 적용한다.
        private static readonly Color YogurtColor = new Color(1f, .94f, .79f);

        private void SetFillingColor()
        {
            MaterialPropertyBlock tint = null;
            if (UsesYogurt)
            {
                tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", YogurtColor);
                tint.SetColor("_Color", YogurtColor);
            }
            paste.GetComponent<Renderer>().SetPropertyBlock(tint);
            carriedPaste.GetComponent<Renderer>().SetPropertyBlock(tint);
            filling.GetComponent<Renderer>().SetPropertyBlock(tint);
        }

        public void BeginPaste(TextMeshProUGUI title, TextMeshProUGUI liveRating)
        {
            guide = title;
            rating = liveRating;
            ShowStoveHint(false);
            rackPosition = pot.localPosition;
            ingredientIndex = 0;
            phase = Phase.PickPot;
            SetFillingColor();
            guide.text = UsesYogurt ? "요거트 크림   ·   뒤쪽 냄비를 클릭해 가져오세요"
                : "팥앙금   ·   뒤쪽 냄비를 클릭해 화구에 올리세요";
            // 추가: 오븐에서 익혀 펴 둔 찹쌀피로 팥앙금을 감싼다.
            rating.text = "찹쌀피 준비 완료";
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
                    guide.text = restoring ? (UsesYogurt ? "크림 담는 중" : "앙금 담는 중") : "냄비 올리는 중";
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
            string first = UsesYogurt ? "요거트" : "팥";
            guide.text = ingredientIndex == 0 ? $"왼쪽 {first} 클릭   ·   냄비에 넣기" : "오른쪽 설탕을 클릭해 넣으세요";
            rating.text = $"{(UsesYogurt ? "크림" : "앙금")} 재료   {ingredientIndex} / 2";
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
            if (UsesYogurt)
            {
                paste.localScale = new Vector3(.42f, .008f, .42f);
                paste.gameObject.SetActive(true);
            }
            else beans.gameObject.SetActive(true);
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
            // 추가: 요거트는 불을 켜지 않고 설탕과 함께 젓는다.
            if (UsesYogurt)
            {
                guide.text = "왼쪽 버튼을 누른 채 냄비 안을 원으로 저어 주세요";
                rating.text = "요거트 크림   0%";
                return;
            }
            guide.text = "왼쪽 버튼으로 불 조절   ·   35~75%를 유지하며 냄비 안을 원으로 저으세요";
            rating.text = "누르면 가열   ·   놓으면 식히기";
        }

        private void Simmer(float dt, Vector2 pointer, bool held)
        {
            if (UsesYogurt)
            {
                if (held && Stir(pointer, dt)) stirred += dt;
                float mixed = Mathf.Clamp01(stirred / recipe.PasteSeconds);
                // 추가: 속재료가 섞이는 모습은 팥앙금과 같은 함수를 사용한다.
                SetFillingProgress(mixed);
                rating.text = $"요거트 크림   {mixed:P0}";
                if (mixed >= 1) CollectFilling();
                return;
            }
            if (!heating)
            {
                if (!held) return;
                heating = true;
                elapsed = 0;
                flame.gameObject.SetActive(true);
            }

            heat = Mathf.Clamp01(heat + (held ? 0.46f : -0.34f) * dt);
            flame.localScale = new Vector3(1, 0.2f + heat, 1);
            // 추가: 슬라이더의 적정 화력 구간과 같은 기준으로 판정한다.
            bool warm = CookingMethods.IsWarm(heat);
            bool stirring = Stir(pointer, dt);
            if (warm && stirring) stirred += dt;

            float progress = Mathf.Clamp01(elapsed / recipe.PasteSeconds);
            beans.localScale = Vector3.one * (1 - progress);
            SetFillingProgress(progress);
            string hint = heat < CookingMethods.MinHeat ? "가열하세요" : !warm ? "버튼을 놓으세요" : stirring ? "좋아요!" : "저어 주세요";
            rating.text = $"열기 {heat:P0}   ·   {hint}   ·   {progress:P0}";
            if (progress < 1) return;

            flame.gameObject.SetActive(false);
            CollectFilling();
        }

        // 추가: 팥앙금과 요거트 크림의 수거 단계를 공유한다.
        private void CollectFilling()
        {
            spoon.gameObject.SetActive(false);
            phase = Phase.Collect;
            guide.text = UsesYogurt ? "냄비를 클릭해 요거트 크림을 담으세요" : "냄비를 클릭해 완성된 앙금을 담으세요";
            rating.text = UsesYogurt ? "요거트 크림 완성" : "팥앙금 완성";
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
