using UnityEngine;

namespace Oisiku
{
    public sealed partial class IngredientCabinet
    {
        // 추가: 기존 볼을 손질대와 오븐으로 옮겼다가 원래 반죽대에 돌려놓는다.
        private Transform bowlHome;
        private Vector3 bowlPosition, bowlSize, flourPosition;
        private Quaternion bowlRotation, spoonRotation;
        private Quaternion swirlRotation;
        private bool bowlVisible;
        private Vector3 spoonPosition;

        internal Transform MoveWrapperBowl(Transform station, SeolgiCooking.Step step)
        {
            bowlHome = bowl.parent;
            bowlVisible = bowl.gameObject.activeSelf;
            swirlRotation = swirl.transform.localRotation;
            bowlPosition = bowl.localPosition;
            bowlRotation = bowl.localRotation;
            bowlSize = bowl.localScale;
            flourPosition = flour.localPosition;
            spoonRotation = spatula.transform.localRotation;
            spoonPosition = spatula.transform.localPosition;
            bool oven = step == SeolgiCooking.Step.BakeWrapper;
            bowl.SetParent(station, false);
            bowl.SetLocalPositionAndRotation(oven ? Vector3.up * .067f : Vector3.zero, Quaternion.identity);
            bowl.localScale = Vector3.one * (oven ? .74f : .79f);
            bowl.gameObject.SetActive(true);
            EmptyBowl();
            if (step == SeolgiCooking.Step.MixWrapperDough)
            {
                for (int i = 0; i < remaining.Count; i++)
                {
                    var item = remaining[i];
                    Place(item, station, new Vector3(-.43f, 0, (1 - i) * .26f));
                    item.model.localScale = Vector3.one * .8f;
                }
            }
            else
            {
                flour.gameObject.SetActive(true);
                flour.localScale = Vector3.Scale(flourScale, new Vector3(.76f, 2f, .76f));
            }
            return bowl;
        }

        // 추가: 따뜻한 물과 전분은 손질대에 비치해 별도 재고 없이 쓴다.
        internal Transform WrapperSupply(Transform station, bool water)
        {
            var supply = new GameObject(water ? "Warm water" : "Starch").transform;
            supply.SetParent(station, false);
            supply.localPosition = new Vector3(.425f, 0, 0);
            var rim = Object.Instantiate(bowl, supply, false);
            rim.localPosition = Vector3.zero;
            rim.localScale = Vector3.one * .32f;
            var contents = rim.Find(flour.name);
            contents.gameObject.SetActive(true);
            contents.localScale = flourScale;
            TintWrapper(contents, water ? new Color(.48f, .84f, 1f) : Color.white);
            return supply;
        }

        private static void TintWrapper(Transform model, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
                part.SetPropertyBlock(block);
        }

        internal void PrepareWrapperMix()
        {
            swirl.SetActive(false);
            spatula.SetActive(false);
        }

        internal void AddWarmWater()
        {
            spatula.SetActive(true);
            swirl.SetActive(true);
            flour.localScale = flourScale;
            TintWrapper(flour, new Color(1f, .94f, .84f));
        }

        internal void StirWrapper(float angle)
        {
            var rotation = Quaternion.AngleAxis(angle, Vector3.up);
            spatula.transform.localPosition = rotation * spoonPosition;
            spatula.transform.localRotation = rotation * spoonRotation;
            swirl.transform.localRotation = rotation;
        }

        internal void KneadWrapper(int count)
        {
            flour.localPosition = flourPosition + Vector3.right * (count % 2 == 0 ? 0 : .05f);
            flour.localScale = Vector3.Scale(flourScale, new Vector3(.68f, 2.6f, .68f));
        }

        internal void CoatWrapper() => TintWrapper(flour, Color.white);

        internal void StretchWrapper(float amount)
        {
            float size = Mathf.Lerp(.68f, 1f, amount);
            flour.localScale = Vector3.Scale(flourScale, new Vector3(size, Mathf.Lerp(2.6f, .65f, amount), size));
        }

        internal void ReturnWrapperBowl()
        {
            if (!bowlHome) return;
            EmptyBowl();
            swirl.transform.localRotation = swirlRotation;
            foreach (var part in flour.GetComponentsInChildren<Renderer>(true)) part.SetPropertyBlock(null);
            flour.localPosition = flourPosition;
            spatula.transform.SetLocalPositionAndRotation(spoonPosition, spoonRotation);
            bowl.SetParent(bowlHome, false);
            bowl.SetLocalPositionAndRotation(bowlPosition, bowlRotation);
            bowl.localScale = bowlSize;
            bowl.gameObject.SetActive(bowlVisible);
            bowlHome = null;
        }
    }
}
