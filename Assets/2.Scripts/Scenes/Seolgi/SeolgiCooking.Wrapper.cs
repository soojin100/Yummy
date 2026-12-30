using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiCooking
    {
        // 추가: 한정선은 손질대에서 반죽하고 오븐을 거쳐 같은 손질대에서 피를 편다.
        private bool IsWrapperStep => HasBatch && IsWrapperStage(CurrentStep);
        private static bool IsWrapperStage(Step step) =>
            step == Step.찹쌀피반죽 || step == Step.찹쌀피굽기 || step == Step.찹쌀피펴기;

        private static Step WrapperCamera(Step step) => step switch
        {
            Step.찹쌀피반죽 or Step.찹쌀피펴기 => Step.RemoveStems,
            Step.찹쌀피굽기 => Step.Bake,
            _ => step
        };

        private Transform wrapperBowl;
        private Transform wrapperSupply;
        private Vector2 stirDirection;
        private float turns;
        private float wrapperTime;
        private int presses;
        private bool spreading;
        private Vector2 spreadStart;

        private void BeginWrapper()
        {
            wrapperTime = turns = 0f;
            presses = 0;
            spreading = false;
            stirDirection = Vector2.zero;
            bool oven = CurrentStep == Step.찹쌀피굽기;
            Transform table = stage.WrapperStation(oven);
            wrapperBowl = cabinet.MoveWrapperBowl(table, CurrentStep);
            if (oven)
            {
                title.text = "찹쌀피 익히기   ·   알맞게 익었을 때 클릭해서 꺼내세요";
                return;
            }
            bool mix = CurrentStep == Step.찹쌀피반죽;
            wrapperSupply = cabinet.WrapperSupply(table, mix);
            title.text = mix ? "찹쌀가루, 설탕, 소금을 클릭해 볼에 넣으세요" : "반죽을 클릭해 양쪽을 번갈아 치대세요";
            liveRating.text = mix ? cabinet.Progress : "치대기   0 / 4";
        }

        private void TickWrapper(float dt, Vector2 pointer, bool clicked, bool held)
        {
            if (CurrentStep == Step.찹쌀피굽기)
            {
                wrapperTime += dt;
                float progress = wrapperTime / Mathf.Max(.1f, bakeSeconds);
                int score = Mathf.Clamp(4 - Mathf.FloorToInt(Mathf.Abs(progress - 1f) / .1f), 0, 4);
                stage.WrapperHeat(progress);
                string hint = progress < .9f ? "익히는 중" : progress < 1.1f ? "지금 꺼내세요!" : "너무 익었어요";
                liveRating.text = $"{hint}   ·   {progress:P0}   ·   {Ratings[score]}";
                if (clicked || progress >= 1.5f) FinishWrapper(score);
                return;
            }

            if (CurrentStep == Step.찹쌀피반죽 && cabinet.HasTray)
            {
                bool ready = cabinet.TickPour(dt, pointer, clicked, out string hint);
                title.text = ready ? "오른쪽의 따뜻한 물을 클릭해 볼에 부으세요" : hint;
                liveRating.text = cabinet.Progress;
                if (ready) cabinet.PrepareWrapperMix();
                return;
            }
            bool mixing = CurrentStep == Step.찹쌀피반죽;
            if (wrapperSupply && wrapperSupply.gameObject.activeSelf && (mixing || presses == 4))
            {
                if (!clicked || !stage.WrapperHit(wrapperSupply, pointer)) return;
                wrapperSupply.gameObject.SetActive(false);
                if (mixing)
                {
                    cabinet.AddWarmWater();
                    title.text = "볼 가장자리를 누르고 시계 방향으로 두 바퀴 저으세요";
                    liveRating.text = "시계 방향 ↻   0%";
                }
                else
                {
                    cabinet.CoatWrapper();
                    title.text = "반죽을 식힌 뒤 가운데에서 바깥으로 드래그해 펴세요";
                    liveRating.text = "식히는 중";
                }
                return;
            }
            Vector2 center = stage.WrapperPoint(wrapperBowl.TransformPoint(Vector3.up * .12f));
            Vector2 offset = pointer - center;
            float radius = Mathf.Max(1f, Vector2.Distance(center,
                stage.WrapperPoint(wrapperBowl.TransformPoint(new Vector3(.4f, .12f, 0)))));
            if (mixing)
            {
                if (!held || offset.magnitude < radius * .2f || offset.magnitude > radius * 1.15f)
                {
                    stirDirection = Vector2.zero;
                    return;
                }
                float angle = Vector2.SignedAngle(stirDirection, offset);
                if (stirDirection != Vector2.zero && Mathf.Abs(angle) < 90f)
                    turns = Mathf.Clamp(turns - angle, 0, 720);
                stirDirection = offset;
                cabinet.StirWrapper(turns);
                liveRating.text = $"시계 방향 ↻   {turns / 720f:P0}";
                if (turns >= 720) FinishWrapper(4);
                return;
            }

            if (presses < 4)
            {
                bool left = presses % 2 == 0;
                title.text = left ? "반죽 왼쪽을 클릭해 치대세요" : "반죽 오른쪽을 클릭해 치대세요";
                if (!clicked || offset.magnitude > radius || (offset.x < 0) != left) return;
                presses++;
                cabinet.KneadWrapper(presses);
                liveRating.text = $"치대기   {presses} / 4";
                if (presses == 4) title.text = "오른쪽 전분을 클릭해 반죽에 듬뿍 묻히세요";
                return;
            }
            wrapperTime += dt;
            if (wrapperTime < 2f)
            {
                liveRating.text = $"식히는 중   {wrapperTime / 2f:P0}";
                return;
            }
            if (clicked && offset.magnitude < radius * .5f)
            {
                spreading = true;
                spreadStart = pointer;
            }
            if (!held && !clicked && !spreading) liveRating.text = "식힘 완료   ·   가운데를 잡아당기세요";
            if (!spreading) return;
            float amount = Mathf.Clamp01(Vector2.Distance(pointer, spreadStart) / radius);
            cabinet.StretchWrapper(amount);
            liveRating.text = $"찹쌀피 펴기   {amount:P0}";
            if (amount >= 1f) FinishWrapper(4);
            else if (!held)
            {
                spreading = false;
                cabinet.StretchWrapper(0);
            }
        }

        private void FinishWrapper(int score)
        {
            EndSelection();
            FinishStep(score);
        }

        private void EndWrapper()
        {
            if (wrapperSupply) Destroy(wrapperSupply.gameObject);
            wrapperSupply = null;
            cabinet.ReturnWrapperBowl();
            wrapperBowl = null;
        }
    }
}
