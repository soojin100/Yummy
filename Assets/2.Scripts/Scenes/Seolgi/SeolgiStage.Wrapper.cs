using UnityEngine;

namespace Oisiku
{
    public sealed partial class SeolgiStage
    {
        // 추가: 기존 손질대 위의 딸기와 집게를 치우고 반죽 볼을 놓는다.
        internal Transform WrapperStation(bool oven)
        {
            if (oven) return ovenRack;
            Transform table = tongs.parent;
            if (!prepStrawberries) prepStrawberries = table.Find("Prep Strawberries")?.gameObject;
            HideBerries();
            return table;
        }

        internal Vector2 WrapperPoint(Vector3 world) => view.WorldToScreenPoint(world);

        internal bool WrapperHit(Transform model, Vector2 pointer)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            foreach (var surface in model.GetComponentsInChildren<Renderer>())
                if (surface.bounds.IntersectRay(ray)) return true;
            return false;
        }

        internal void WrapperHeat(float progress)
        {
            Color light = progress < .9f ? new Color(1f, .52f, .08f)
                : progress < 1.1f ? Color.green : Color.red;
            Paint(ovenLamp, light);
        }
    }
}
