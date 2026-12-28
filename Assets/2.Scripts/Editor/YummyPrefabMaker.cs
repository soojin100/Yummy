using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Oisiku.EditorTools
{
    /// <summary>
    /// 프리팹 전면 재구성.
    /// 1) 씬의 기존 프리팹 인스턴스를 모두 Unpack 하고 Assets/Prefabs/*.prefab 삭제(초기화).
    /// 2) "기구"(MonoBehaviour 가 붙은 기능 오브젝트)만 프리팹화.
    ///    - 래퍼(Transform/RectTransform 만 있는 그룹 노드: Shelves, Stations, 8그룹)는 프리팹 안 하고 자식으로 하강.
    ///    - 시스템/인프라(Camera, Light, Canvas, EventSystem, InputModule)는 제외.
    ///    - 정적 지오메트리(스크립트 없는 벽/바닥 등)는 제외.
    ///    - 구조가 동일한 기구(예: Display 1~5)는 "공용 프리팹 1개" + 나머지는 ConvertToPrefabInstance.
    /// 오브젝트를 파괴하지 않으므로 씬/스크립트 참조가 유지된다. 1회용 유틸.
    /// </summary>
    public static class YummyPrefabMaker
    {
        static readonly string[] Groups =
        {
            "Environment", "Store", "Ingredients", "Markers", "Actors", "UI", "_Systems", "Kitchen",
        };

        const string Root = "Assets/Prefabs";

        [MenuItem("Tools/Yummy/Rebuild Prefabs (Fix)")]
        public static void Rebuild()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                EditorUtility.DisplayDialog("Yummy", "활성 씬이 없습니다. RiceShopScene을 열고 다시 실행하세요.", "확인");
                return;
            }

            var roots = scene.GetRootGameObjects();

            // ---- 1) 초기화: 기존 프리팹 인스턴스 Unpack ----
            int unpacked = 0;
            foreach (var r in roots)
            {
                foreach (var t in r.GetComponentsInChildren<Transform>(true).ToArray())
                {
                    if (t == null) continue;
                    var go = t.gameObject;
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                    {
                        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.UserAction);
                        unpacked++;
                    }
                }
            }

            // 기존 프리팹 에셋 삭제
            int deleted = 0;
            if (AssetDatabase.IsValidFolder(Root))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (AssetDatabase.DeleteAsset(path)) deleted++;
                }
            }
            AssetDatabase.Refresh();
            EnsureFolder(Root);

            // ---- 2) 기구 수집 (그룹 하위에서 규칙에 맞는 노드) ----
            var targets = new List<GameObject>();
            foreach (var gname in Groups)
            {
                var group = scene.GetRootGameObjects().FirstOrDefault(g => g.name == gname);
                if (group == null) continue;
                foreach (Transform c in group.transform) Collect(c, targets);
            }

            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("Yummy",
                    "기구 대상이 없습니다. 씬을 Reload 했는지 확인하세요.", "확인");
                return;
            }

            // ---- 3) 동일 구조끼리 묶어 공용 프리팹 + 나머지 인스턴스 전환 ----
            var bySig = new Dictionary<string, List<GameObject>>();
            foreach (var go in targets)
            {
                string sig = Signature(go.transform);
                if (!bySig.TryGetValue(sig, out var list)) { list = new List<GameObject>(); bySig[sig] = list; }
                list.Add(go);
            }

            var log = new StringBuilder();
            int created = 0, shared = 0, instances = 0, failed = 0;
            foreach (var members in bySig.Values)
            {
                var first = members[0];
                string baseName = members.Count > 1 ? SharedName(first.name) : first.name;
                string path = AssetDatabase.GenerateUniqueAssetPath($"{Root}/{Sanitize(baseName)}.prefab");
                var asset = PrefabUtility.SaveAsPrefabAssetAndConnect(first, path, InteractionMode.UserAction, out bool ok);
                if (!ok || asset == null) { log.AppendLine($"[실패] {first.name}"); failed++; continue; }
                created++;
                if (members.Count > 1) shared++;
                log.AppendLine($"[프리팹] {path}  x{members.Count}");

                for (int i = 1; i < members.Count; i++)
                {
                    try
                    {
                        var s = new ConvertToPrefabInstanceSettings
                        {
                            changeRootNameToAssetName = false,
                            componentsNotMatchedBecomesOverride = true,
                            gameObjectsNotMatchedBecomesOverride = true,
                            recordPropertyOverridesOfMatches = true,
                            objectMatchMode = ObjectMatchMode.ByHierarchy,
                        };
                        PrefabUtility.ConvertToPrefabInstance(members[i], asset, s, InteractionMode.UserAction);
                        instances++;
                    }
                    catch (System.Exception e) { log.AppendLine($"   [전환실패] {members[i].name}: {e.Message}"); failed++; }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log($"[YummyPrefabMaker] 초기화 unpack {unpacked}, 삭제 {deleted}  →  기구 프리팹 {created}개(공용 {shared}), 인스턴스 전환 {instances}, 실패 {failed}\n{log}");
            EditorUtility.DisplayDialog("Yummy Rebuild Prefabs",
                $"초기화: 기존 {deleted}개 삭제\n\n기구 프리팹 {created}개 (공용 {shared}개)\n중복→인스턴스 전환 {instances}개\n실패 {failed}개\n\n자세한 목록은 Console.\n확인 후 Ctrl+S로 씬 저장하세요.", "확인");
        }

        // 규칙: 시스템이면 자식만 하강, 기능(MonoBehaviour)있으면 그 노드가 기구=대상(하강X), 그 외 래퍼면 자식 하강
        static void Collect(Transform t, List<GameObject> outList)
        {
            var go = t.gameObject;
            if (IsSystem(go))
            {
                foreach (Transform c in t) Collect(c, outList);   // 캔버스 루트 등은 통과, 내부 패널만
                return;
            }
            if (HasFunctional(go))
            {
                outList.Add(go);   // 기구 하나 = 이 서브트리 통째 프리팹 (더 안 내려감)
                return;
            }
            foreach (Transform c in t) Collect(c, outList);       // 래퍼/정적 → 하강
        }

        static bool IsSystem(GameObject go)
        {
            if (go.GetComponent<Camera>() || go.GetComponent<Light>() || go.GetComponent<Canvas>()) return true;
            foreach (var mb in go.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                var n = mb.GetType().Name;
                if (n == "EventSystem" || n.Contains("InputModule")) return true;
            }
            return false;
        }

        static bool HasFunctional(GameObject go)
        {
            foreach (var mb in go.GetComponents<MonoBehaviour>())
                if (mb != null) return true;
            return false;
        }

        static string Signature(Transform t)
        {
            var sb = new StringBuilder();
            var comps = t.GetComponents<Component>().Where(c => c != null)
                         .Select(c => c.GetType().Name).OrderBy(x => x);
            sb.Append('{').Append(string.Join(",", comps));
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) sb.Append("|m=").Append(mf.sharedMesh.name);
            // 머티리얼(겉보기/상태)은 프리팹을 나누는 기준이 아니라 인스턴스 오버라이드로 둔다 → 지문에서 제외.
            var cs = new List<string>();
            foreach (Transform c in t) cs.Add(Signature(c));
            cs.Sort(System.StringComparer.Ordinal);
            sb.Append('[').Append(string.Join("", cs)).Append("]}");
            return sb.ToString();
        }

        static string SharedName(string name)
        {
            string n = System.Text.RegularExpressions.Regex.Replace(name, @"[\s_]*\(?\d+\)?$", "").Trim();
            return string.IsNullOrEmpty(n) ? name : n;
        }

        static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static string Sanitize(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Trim();
        }
    }
}
