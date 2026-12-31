using System.Collections.Generic;
using UnityEngine;

namespace Oisiku
{
    // 추가: 한 쌍을 단일 메시로 합쳐 기존 조각 수량과 Renderer 표시 상태를 그대로 따른다.
    internal sealed class ChapssalSectionView
    {
        private readonly Mesh mesh;
        private readonly Texture2D colors;
        private readonly MaterialPropertyBlock block = new();

        // 추가: 조립에 쓰는 프리팹의 완성 형태를 합쳐 진열 조각마다 한 번만 그린다.
        internal ChapssalSectionView(bool handTray)
        {
            var slice = Resources.Load<GameObject>("ChapssalCake/CakeSlice");
            var parts = slice.GetComponentsInChildren<MeshFilter>(true);
            var combined = new CombineInstance[parts.Length];
            var uv = new List<Vector2>();
            colors = new Texture2D(parts.Length, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            Vector3 scale = handTray ? new Vector3(2.05f, 16.4f, 3.28f) : new Vector3(2.4f, 3.1f, 2.05f);
            var fit = Matrix4x4.TRS(new Vector3(0, handTray ? -.42f : -.5f, 0), Quaternion.identity, scale);
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var material = part.GetComponent<Renderer>().sharedMaterial;
                colors.SetPixel(i, 0, material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color);
                combined[i] = new CombineInstance
                {
                    mesh = part.sharedMesh,
                    transform = fit * slice.transform.worldToLocalMatrix * part.transform.localToWorldMatrix
                };
                Vector2 sample = new Vector2((i + .5f) / parts.Length, .5f);
                for (int j = 0; j < part.sharedMesh.vertexCount; j++) uv.Add(sample);
            }
            colors.Apply(false, true);
            mesh = new Mesh { name = "Chapssal cake slice" };
            mesh.CombineMeshes(combined);
            mesh.SetUVs(0, uv);
        }

        internal ChapssalSectionView(bool strawberry, bool handTray)
        {
            var parts = new List<CombineInstance>();
            colors = new Texture2D(8, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            ChapssalCooking.BuildSection(strawberry, (layer, color) =>
            {
                int index = parts.Count / 2;
                colors.SetPixel(index, 0, color);
                var uv = new Vector2[layer.vertexCount];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2((index + .5f) / 8, .5f);
                layer.uv = uv;
                for (int side = -1; side <= 1; side += 2)
                {
                    // 추가: 손에 든 쟁반은 카메라 쪽으로 기울이고 진열용은 위를 향하게 한다.
                    Vector3 scale = handTray ? new Vector3(1.5f, 12f, 2.4f) : new Vector3(1.5f, 4f, 1.5f);
                    var rotation = Quaternion.Euler(handTray ? 48f : 90f, 0, 0);
                    var position = new Vector3(side * .25f, handTray ? 1.42f : .12f, 0);
                    parts.Add(new CombineInstance
                    {
                        mesh = layer,
                        transform = Matrix4x4.TRS(position, Quaternion.identity, scale) * Matrix4x4.Rotate(rotation)
                    });
                }
            });
            colors.Apply(false, true);
            mesh = new Mesh { name = strawberry ? "Strawberry halves" : "Muscat halves" };
            mesh.CombineMeshes(parts.ToArray());
            for (int i = 0; i < parts.Count; i += 2) Object.Destroy(parts[i].mesh);
        }

        // 추가: 원본 메시와 재질은 일반 떡의 모양 갱신에 계속 사용한다.
        internal Renderer Create(Renderer piece)
        {
            var model = new GameObject(mesh.name) { layer = piece.gameObject.layer };
            model.transform.SetParent(piece.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface = model.AddComponent<MeshRenderer>();
            surface.sharedMaterial = piece.sharedMaterial;
            block.SetTexture("_BaseMap", colors);
            block.SetTexture("_MainTex", colors);
            block.SetColor("_BaseColor", Color.white);
            block.SetColor("_Color", Color.white);
            surface.SetPropertyBlock(block);
            return surface;
        }

        internal void Release()
        {
            Object.Destroy(mesh);
            Object.Destroy(colors);
        }
    }
}
