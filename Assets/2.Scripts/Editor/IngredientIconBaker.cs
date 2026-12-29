using System.IO;
using UnityEditor;
using UnityEngine;
using Oisiku;

namespace Oisiku.Boxes.EditorTools
{
    // 재료 3D 프리팹을 투명 배경 아이콘(PNG 스프라이트)으로 굽는다 → Resources/MenuArt/ing_{ID}.png.
    // 설기 썸네일과 같은 컷아웃 방식, 게임 속 재료 모습 그대로.
    public static class IngredientIconBaker
    {
        const int Size = 256;
        const string OutDir = "Assets/Resources/MenuArt";

        [System.Serializable] class Wrapper { public RiceIngredientTable.Row[] Rows; }

        static RiceIngredientTable.Row[] LoadRows()
        {
            var asset = Resources.Load<TextAsset>("Tables/RiceIngredientTable");
            if (!asset) { Debug.LogError("[IconBaker] Tables/RiceIngredientTable.json 을 찾지 못했습니다."); return new RiceIngredientTable.Row[0]; }
            return JsonUtility.FromJson<Wrapper>(asset.text)?.Rows ?? new RiceIngredientTable.Row[0];
        }

        [MenuItem("Tools/Yummy/Bake Ingredient Icons")]
        public static void Bake()
        {
            var rows = LoadRows();
            Directory.CreateDirectory(OutDir);

            // 전용 렌더 리그(임시).
            var camGo = new GameObject("~IconCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.orthographic = true;
            cam.cullingMask = ~0;
            var urp = camGo.GetComponent("UniversalAdditionalCameraData");
            if (urp != null)
            {
                var so = new SerializedObject(urp);
                var pp = so.FindProperty("m_RenderPostProcessing");
                if (pp != null) { pp.boolValue = false; so.ApplyModifiedProperties(); }
            }

            var lightGo = new GameObject("~IconLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(40f, 30f, 0f);

            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            int baked = 0, missing = 0;
            float far = 5000f;
            cam.transform.position = new Vector3(far, far, far); // 멀리 두고 각 아이템만 가져와 찍는다.

            foreach (var row in rows)
            {
                var prefab = Resources.Load<GameObject>(row.PrefabPath);
                if (!prefab) { missing++; Debug.LogWarning($"[IconBaker] 프리팹 없음: {row.PrefabPath} (ID {row.ID} {row.Name})"); continue; }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.position = new Vector3(far, far, far);
                // 모델은 프리팹 고유(업라이트) 방향 그대로 둔다. 강제 기울임(15,25,0)은 상자/그릇을
                // 뒤로 눕혀 시점을 망가뜨렸음. 보는 각도는 아래 카메라 dir 로만 만든다.
                inst.transform.rotation = Quaternion.identity;

                var rends = inst.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0) { Object.DestroyImmediate(inst); missing++; continue; }
                var bounds = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) bounds.Encapsulate(rends[i].bounds);

                var center = bounds.center;
                float extent = bounds.extents.magnitude;
                cam.orthographicSize = extent * 1.15f;
                var dir = new Vector3(0.35f, 0.45f, -1f).normalized;
                cam.transform.position = center - dir * (extent * 4f + 2f);
                cam.transform.LookAt(center);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = extent * 20f + 50f;

                var prev = RenderTexture.active;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                var path = $"{OutDir}/ing_{row.ID}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(inst);
                baked++;
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);

            AssetDatabase.Refresh();

            // 스프라이트 임포트 설정.
            foreach (var row in rows)
            {
                var path = $"{OutDir}/ing_{row.ID}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.SaveAndReimport();
                }
            }

            Debug.Log($"[IconBaker] 완료 — 아이콘 {baked}개 생성, 누락 {missing}개. 경로 {OutDir}/ing_<ID>.png");
        }
    }
}
