using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    // 추가: 기존 떡 조각의 높이에 따라 색을 입힌다. 조각마다 오브젝트를 늘리지 않는다.
    internal sealed class LayeredCakeView
    {
        private Mesh cube;
        private readonly Dictionary<int, Texture2D> textures = new();

        public void Apply(Renderer piece, RiceCakeTable.Row recipe, Transform cutPiece)
        {
            var filter = piece.GetComponent<MeshFilter>();
            if (!cube)
            {
                // 추가: 찹쌀떡을 담았던 진열 칸 대신 절단대의 사각 조각을 원본으로 사용한다.
                cube = Object.Instantiate(cutPiece.GetComponent<MeshFilter>().sharedMesh);
                cube.name = "Layered Rice Cake";
                Vector3[] vertices = cube.vertices;
                var uv = new Vector2[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                    uv[i] = new Vector2(0.5f, vertices[i].y + 0.5f);
                cube.uv = uv;
            }
            filter.sharedMesh = cube;

            if (!textures.TryGetValue(recipe.ID, out var colors))
            {
                colors = new Texture2D(1, recipe.Doughs.Length, TextureFormat.RGBA32, false)
                {
                    name = recipe.Name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point
                };
                for (int i = 0; i < recipe.Doughs.Length; i++)
                    colors.SetPixel(0, i, recipe.Doughs[i].Tint);
                colors.Apply(false, true);
                textures.Add(recipe.ID, colors);
            }

            var style = new MaterialPropertyBlock();
            style.SetTexture("_BaseMap", colors);
            style.SetTexture("_MainTex", colors);
            style.SetColor("_BaseColor", Color.white);
            style.SetColor("_Color", Color.white);
            piece.SetPropertyBlock(style);
        }

        public void Release()
        {
            foreach (var texture in textures.Values) Object.Destroy(texture);
            if (cube) Object.Destroy(cube);
        }
    }
}
