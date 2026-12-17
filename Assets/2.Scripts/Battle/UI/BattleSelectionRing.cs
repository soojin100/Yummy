using UnityEngine;
using UnityEngine.UI;

public sealed class BattleSelectionRing : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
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
