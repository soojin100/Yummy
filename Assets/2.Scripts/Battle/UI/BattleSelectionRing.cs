using UnityEngine;
using UnityEngine.UI;

public sealed class BattleSelectionRing : MaskableGraphic
{
    // 추가: 바닥 링과 같은 캔버스에 글꼴이나 외부 이미지가 필요 없는 선택 화살표를 그린다.
    private bool _arrow;

    public static RectTransform CreateArrow(Transform parent, string name, Color tint)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        obj.transform.SetParent(parent, false);
        var graphic = obj.AddComponent<BattleSelectionRing>();
        graphic._arrow = true;
        graphic.raycastTarget = false;
        graphic.color = tint;
        var rect = graphic.rectTransform;
        rect.sizeDelta = new Vector2(72, 54);
        rect.pivot = new Vector2(.5f, 0);
        obj.SetActive(false);
        return rect;
    }

    private static void Chevron(VertexHelper mesh, Color tint, float width, float height, float y)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(new Vector2(-width,y+height), tint, Vector2.zero);
        mesh.AddVert(new Vector2(0,y+height*.66f), tint, Vector2.zero);
        mesh.AddVert(new Vector2(width,y+height), tint, Vector2.zero);
        mesh.AddVert(new Vector2(0,y), tint, Vector2.zero);
        mesh.AddTriangle(start, start+1, start+3);
        mesh.AddTriangle(start+1, start+2, start+3);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (_arrow)
        {
            Chevron(mesh, new Color32(30,23,38,245), 36, 54, 0);
            Chevron(mesh, color, 28, 40, 8);
            return;
        }
        const int segments = 48;
        Rect rect = rectTransform.rect;
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2 / segments;
            Vector2 radius = Vector2.Scale(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), rect.size * .5f);
            mesh.AddVert(rect.center + radius, color, Vector2.zero);
            mesh.AddVert(rect.center + radius * .91f, color, Vector2.zero);
            if (i == 0) continue;
            int j = i * 2;
            mesh.AddTriangle(j - 2, j - 1, j);
            mesh.AddTriangle(j, j - 1, j + 1);
        }
    }
}
