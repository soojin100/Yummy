using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiStage
    {
        public void Grind(float progress, float angle)
        {
            crank.localRotation = Quaternion.RotateTowards(crank.localRotation, Quaternion.Euler(0f, angle, 0f), 650f * Time.deltaTime);
            leaves.localScale = Vector3.one * (1f - progress);
            Raise(powder, progress * 0.11f);
        }

        public void ResetBerries()
        {
            foreach (GameObject cap in caps)
                if (cap) cap.SetActive(true);
            if (prepStrawberries) prepStrawberries.SetActive(true);
            tongs.gameObject.SetActive(true);
            MoveTongs(Vector2.zero);
        }

        public void HideBerries()
        {
            if (prepStrawberries) prepStrawberries.SetActive(false);
            if (tongs) tongs.gameObject.SetActive(false);
        }

        public void MoveTongs(Vector2 tip)
        {
            tongs.localPosition = new Vector3(tip.x * 0.46f, 0.16f, tip.y * 0.32f);
        }

        // 집게 끝과 꼭지를 같은 작업대 좌표에서 비교한다.
        public bool TryPick()
        {
            Vector3 tip = tongs.TransformPoint(new Vector3(0f, 0f, 0.012f));
            foreach (GameObject cap in caps)
            {
                if (!cap || !cap.activeInHierarchy) continue;
                Vector3 offset = cap.transform.InverseTransformPoint(tip);
                if (offset.x * offset.x + offset.z * offset.z > 0.065f * 0.065f) continue;

                cap.SetActive(false);
                return true;
            }
            return false;
        }

        public void Blend(float progress, bool running, float heat, float deltaTime, bool cooling)
        {
            // 추가: 케이크처럼 꼭지 제거를 건너뛴 경우에도 믹서기 안의 딸기와 즙을 연결한다.
            if (!chunks) chunks = rotor.parent.Find("Jar/Fruit chunks");
            if (!juice) juice = rotor.parent.Find("Jar/Juice");
            if (running) spin += deltaTime * 640f;
            rotor.localRotation = Quaternion.Euler(0f, spin, 0f);
            chunks.localRotation = Quaternion.Euler(0f, spin * 0.55f, 0f);
            chunks.localScale = Vector3.one * (1f - progress);
            Raise(juice, progress * 0.18f);

            heatLight.SetActive(cooling || heat >= 0.65f);
            Color color = cooling ? Color.red : new Color(1f, 0.48f, 0.02f);
            // 플레이 중 스크립트 리로드로 비직렬화 필드가 초기화된 경우에도 복구한다.
            if (lampColor == null) Initialize();
            lampColor.SetColor("_BaseColor", color);
            lampColor.SetColor("_Color", color);
            warningLamp.SetPropertyBlock(lampColor);
        }
    }
}
