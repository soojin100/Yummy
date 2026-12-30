using TMPro;
using UnityEngine;

namespace Oisiku
{
    public sealed partial class ChapssalCooking
    {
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
            // 추가: 한정선은 박자 입력 대신 과일을 직접 감싼다.
            BeginFruit();
            if (IsFruitShaping) return;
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
            // 추가: 각 박자의 점수를 공통 평균으로 계산한다.
            score = CookingMethods.AverageScore(points, recipe.BeatCount);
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
            AudioClip clip = AudioClip.Create("찹쌀떡 빚기", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void EndShaping()
        {
            // 추가: 작업대의 과일을 정리한다.
            ClearFruit();
            if (board) board.gameObject.SetActive(false);
        }
    }
}
