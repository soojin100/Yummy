using TMPro;
using UnityEngine;

namespace RainbowBridge
{
    // 추가: 찹쌀떡 전용 조리 동작. 작업대 진입과 최종 등급은 SeolgiCooking에서 관리한다.
    [System.Serializable]
    public sealed class MochiCooking
    {
        [Header("가스레인지")]
        [SerializeField] private Camera view;
        [SerializeField] private Oisiku.Boxes.StoreKitchen kitchen;
        [SerializeField] private Transform stoveStation;
        [SerializeField] private Transform burner;
        [SerializeField] private GameObject stationHint;
        [SerializeField] private Transform pot;
        [SerializeField] private Transform flame;
        [SerializeField] private Transform beans;
        [SerializeField] private Transform paste;
        [SerializeField] private Transform spoon;
        [SerializeField] private Transform[] ingredientSlots;
        [SerializeField] private GameObject carriedPaste;

        [Header("떡 빚기")]
        [SerializeField] private Transform board;
        [SerializeField] private Transform dough;
        [SerializeField] private Transform filling;
        [SerializeField] private Transform ring;
        [SerializeField] private GameObject face;

        private enum Phase { PickPot, PlacePot, Add, Pour, Simmer, Collect, Restore }
        private Phase phase;
        private RiceCakeTable.Row recipe;
        private readonly Transform[] ingredients = new Transform[2];
        private TextMeshProUGUI guide;
        private TextMeshProUGUI rating;
        private Transform previousStation;
        private Vector3 rackPosition;
        private int ingredientIndex;
        private float elapsed;
        private float heat;
        private float stirred;
        private float spoonAngle;
        private bool heating;

        public void ReserveFilling(RiceCakeTable.Row row, IngredientCabinet cabinet)
        {
            recipe = row;
            for (int i = 0; i < ingredients.Length; i++)
                ingredients[i] = cabinet.TakeFilling(row.FillingIDs[i]);
        }

        public void ShowStoveHint(bool visible)
        {
            if (stationHint && stationHint.activeSelf != visible)
                stationHint.SetActive(visible);
        }

        // 추가: 매장이 E 입력의 거리와 시선을 검사하는 프레임에만 화구를 연결한다.
        private static int StoveIndex => Oisiku.Boxes.StoreKitchen.Station(SeolgiCooking.Step.팥앙금);

        public void TargetStoveForInput()
        {
            if (!kitchen || !stoveStation || previousStation) return;
            previousStation = kitchen.stations[StoveIndex];
            kitchen.stations[StoveIndex] = stoveStation;
        }

        public void RestoreStation()
        {
            if (!previousStation) return;
            if (kitchen && kitchen.stations[StoveIndex] == stoveStation)
                kitchen.stations[StoveIndex] = previousStation;
            previousStation = null;
        }

        public void BeginPaste(TextMeshProUGUI title, TextMeshProUGUI liveRating)
        {
            guide = title;
            rating = liveRating;
            RestoreStation();
            ShowStoveHint(false);
            rackPosition = pot.localPosition;
            ingredientIndex = 0;
            phase = Phase.PickPot;
            guide.text = "팥앙금   ·   뒤쪽 냄비를 클릭해 화구에 올리세요";
            rating.text = "찐 반죽 준비 완료";
        }

        private bool Picked(Transform model, Vector2 pointer)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            foreach (var part in model.GetComponentsInChildren<Renderer>())
                if (part.bounds.IntersectRay(ray)) return true;
            return false;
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

        public void ResetStove()
        {
            // 씬 종료 시 재료나 작업대가 조리 컨트롤러보다 먼저 파괴될 수 있다.
            if (pot) pot.localPosition = rackPosition;
            if (beans)
            {
                beans.localScale = Vector3.one;
                beans.gameObject.SetActive(false);
            }
            if (paste) paste.gameObject.SetActive(false);
            if (spoon) spoon.gameObject.SetActive(false);
            if (flame) flame.gameObject.SetActive(false);
            foreach (var item in ingredients)
                if (item) item.gameObject.SetActive(false);
        }

        private float interval;
        private int beat;
        private int points;
        private int lastCue;
        private float bounce;
        private AudioClip tapSound;
        private static readonly string[] Judgments = { "아쉬워요", "조금 더", "괜찮아요", "좋아요", "완벽해요!" };

        public void BeginShaping(TextMeshProUGUI title, TextMeshProUGUI liveRating)
        {
            guide = title;
            rating = liveRating;
            guide.text = "떡 빚기   ·   분홍 원이 금색 원과 만날 때 클릭 또는 스페이스!";
            rating.text = "두 박자 준비";
            interval = 60f / recipe.BeatBPM;
            elapsed = -2 * interval;
            lastCue = -3;
            beat = points = 0;
            bounce = 0;
            carriedPaste.SetActive(false);
            board.gameObject.SetActive(true);
            ring.gameObject.SetActive(true);
            UpdateShape(0);
            if (!tapSound) tapSound = CreateTap();
        }

        // 박자 중심 전후로 입력을 한 번만 받아 연타가 다음 박자로 넘어가지 않게 한다.
        public bool TickShaping(float dt, bool tap, out int score)
        {
            score = 0;
            elapsed += dt;
            float clock = elapsed / interval;
            int cue = Mathf.FloorToInt(clock);
            if (cue > lastCue && cue < recipe.BeatCount)
            {
                lastCue = cue;
                AudioSource.PlayClipAtPoint(tapSound, board.position, 0.6f);
            }

            float phaseInBeat = Mathf.Repeat(clock, 1);
            float pulse = phaseInBeat < 0.16f
                ? Mathf.SmoothStep(0, 1, phaseInBeat / 0.16f)
                : 1 - Mathf.InverseLerp(0.16f, 1, phaseInBeat);
            float radius = 1 + 0.65f * pulse;
            ring.localScale = Vector3.one * radius;

            float offset = clock - beat;
            if (offset > 0.35f || (tap && offset >= -0.45f))
            {
                float error = Mathf.Abs(offset);
                int value = !tap || error > 0.35f ? 0 : error < 0.09f ? 4 :
                    error < 0.17f ? 3 : error < 0.26f ? 2 : 1;
                points += value;
                beat++;
                bounce = value > 0 ? 1 : 0;
                rating.text = $"{beat} / {recipe.BeatCount}   ·   {Judgments[value]}";
            }

            bounce = Mathf.MoveTowards(bounce, 0, dt * 3.5f);
            UpdateShape((float)beat / recipe.BeatCount);
            if (beat < recipe.BeatCount) return false;

            ring.gameObject.SetActive(false);
            bounce = 0;
            UpdateShape(1);
            score = Mathf.RoundToInt((float)points / recipe.BeatCount);
            return true;
        }

        private void UpdateShape(float progress)
        {
            float hop = Mathf.Sin(bounce * Mathf.PI);
            float width = Mathf.Lerp(0.45f, 0.31f, progress) - hop * 0.025f;
            float height = Mathf.Lerp(0.07f, 0.28f, progress) + hop * 0.025f;
            dough.localScale = new Vector3(width, height, width);
            dough.localPosition = Vector3.up * (height * 0.5f + hop * 0.045f);
            dough.localRotation = Quaternion.Euler(0, 0, (beat % 2 == 0 ? 1 : -1) * hop * 12);
            filling.localScale = Vector3.one * Mathf.Lerp(0.16f, 0.04f, progress);
            filling.localPosition = Vector3.up * (0.12f + hop * 0.045f);
            face.SetActive(progress >= 0.75f);
        }

        // 짧은 나무 두드림 소리를 첫 조리 때 한 번만 생성한다.
        private static AudioClip CreateTap()
        {
            const int rate = 24000;
            float[] samples = new float[1440];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / rate;
                samples[i] = Mathf.Sin(time * 3200) * Mathf.Exp(-85 * time);
            }
            AudioClip clip = AudioClip.Create("MochiTap", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void EndShaping()
        {
            if (board) board.gameObject.SetActive(false);
        }

        public void Release()
        {
            if (tapSound) Object.Destroy(tapSound);
        }
    }
}
