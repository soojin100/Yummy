using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Oisiku.EditorTools
{
    public static class YummyBasketRackRepair
    {
        const string ScenePath = "Assets/1.Scenes/RiceShopScene.unity";
        const string AssetPath = "Assets/Prefabs/Storage/Basket Rack.prefab";
        const string Menu = "Tools/Yummy/Repair Basket Rack Link";

        [MenuItem(Menu)]
        static void Repair()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run in edit mode after compilation.");

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ScenePath || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open only RiceShopScene before running this repair.");

            var stores = scene.GetRootGameObjects().Where(g => g.name == "Store").ToArray();
            if (stores.Length != 1) throw new InvalidOperationException("Expected exactly one Store root.");
            var racks = stores[0].transform.Cast<Transform>().Where(t => t.name == "Basket Rack").ToArray();
            if (racks.Length != 1) throw new InvalidOperationException("Expected exactly one Store/Basket Rack.");
            GameObject rack = racks[0].gameObject;
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetPath);
            if (!asset) throw new InvalidOperationException("Missing rack prefab.");

            if (PrefabUtility.IsOutermostPrefabInstanceRoot(rack) &&
                PrefabUtility.GetCorrespondingObjectFromSource(rack) == asset)
            {
                Debug.Log("Basket Rack already linked to the requested prefab. No changes.");
                return;
            }
            if (PrefabUtility.IsPartOfPrefabInstance(rack) || PrefabUtility.IsPartOfPrefabInstance(stores[0]))
                throw new InvalidOperationException("Rack or Store is already part of a prefab instance.");

            ValidateTopology(rack.transform, asset.transform, "Basket Rack");

            int originalSiblingIndex = rack.transform.GetSiblingIndex();
            var before = Capture(scene, rack);
            string backup = Backup(scene);
            Debug.Log("Basket Rack scene backup: " + backup);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Repair Basket Rack Link");
            bool saved = false;
            try
            {
                var settings = new ConvertToPrefabInstanceSettings
                {
                    recordPropertyOverridesOfMatches = true,
                    componentsNotMatchedBecomesOverride = true,
                    gameObjectsNotMatchedBecomesOverride = true,
                    changeRootNameToAssetName = false,
                    objectMatchMode = ObjectMatchMode.ByHierarchy
                };
                PrefabUtility.ConvertToPrefabInstance(rack, asset, settings, InteractionMode.UserAction);
                rack.transform.SetSiblingIndex(originalSiblingIndex);

                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(rack) ||
                    PrefabUtility.GetCorrespondingObjectFromSource(rack) != asset)
                    throw new InvalidOperationException("Conversion did not establish the requested link.");

                var after = Capture(scene, rack);
                CompareSnapshots(before, after);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Scene save failed.");
                saved = true;
            }
            catch (Exception ex)
            {
                if (!saved)
                {
                    Undo.RevertAllDownToGroup(group);
                    Debug.LogError("Basket Rack repair failed before a successful save. Conversion undo requested. Verify scene against backup " + backup + "\n" + ex);
                }
                throw;
            }
            try
            {
                Undo.CollapseUndoOperations(group);
                Debug.Log("Basket Rack linked and scene saved after snapshot comparison. Backup: " + backup);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Basket Rack scene was saved. Post-save reporting failed: " + ex);
            }
        }

        static void ValidateTopology(Transform scene, Transform asset, string path)
        {
            if (scene.name != asset.name)
                throw new InvalidOperationException("Hierarchy mismatch at " + path);
            bool sceneNested = PrefabUtility.IsAnyPrefabInstanceRoot(scene.gameObject);
            bool assetNested = PrefabUtility.IsAnyPrefabInstanceRoot(asset.gameObject);
            if (sceneNested || assetNested)
            {
                if (!sceneNested || !assetNested)
                    throw new InvalidOperationException("Nested prefab root mismatch at " + path);
                string sceneSource = PrefabSource(scene.gameObject);
                string assetSource = PrefabSource(asset.gameObject);
                Debug.Log("Basket Rack nested source at " + path + " | scene " + sceneSource + " | asset " + assetSource);
                if (sceneSource != assetSource)
                    throw new InvalidOperationException("Nested prefab source mismatch at " + path);
                return;
            }
            if (scene.childCount != asset.childCount)
                throw new InvalidOperationException("Hierarchy mismatch at " + path);
            var sceneTypes = scene.GetComponents<Component>().Select(TypeName).ToArray();
            var assetTypes = asset.GetComponents<Component>().Select(TypeName).ToArray();
            if (sceneTypes.Contains("<missing>") || !sceneTypes.SequenceEqual(assetTypes))
                throw new InvalidOperationException("Component layout mismatch at " + path);
            for (int i = 0; i < scene.childCount; i++)
                ValidateTopology(scene.GetChild(i), asset.GetChild(i), path + "/" + scene.GetChild(i).name);
        }

        static string TypeName(Component c) => c ? c.GetType().AssemblyQualifiedName : "<missing>";

        static string PrefabSource(GameObject root)
        {
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("Missing nested prefab path for " + root.name);
            var source = PrefabUtility.GetCorrespondingObjectFromSourceAtPath(root, path);
            if (!source || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long fileId))
                throw new InvalidOperationException("Missing nested prefab source identity for " + root.name);
            return path + "|" + guid + "|" + fileId.ToString(CultureInfo.InvariantCulture);
        }

        static string RelativePath(Transform target, Transform root)
        {
            var stack = new Stack<string>();
            Transform cur = target;
            while (cur != null)
            {
                stack.Push(cur.name);
                if (cur == root) break;
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }

        static string ReferenceToken(Object value, HashSet<int> inside, Transform rackRoot)
        {
            if (!value) return "null";
            if (value is GameObject go && inside.Contains(go.GetInstanceID()))
                return "rack-go:" + RelativePath(go.transform, rackRoot);
            if (value is Component comp && inside.Contains(comp.GetInstanceID()))
                return "rack-comp:" + RelativePath(comp.transform, rackRoot) + ":" + TypeName(comp);
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out string guid, out long fileId))
                return "asset:" + guid + ":" + fileId.ToString(CultureInfo.InvariantCulture);
            return "scene:" + value.GetInstanceID().ToString(CultureInfo.InvariantCulture);
        }

        sealed class Snapshot
        {
            public readonly Dictionary<string, string> External = new Dictionary<string, string>();
            public readonly List<string> RackObjects = new List<string>();
        }

        static Snapshot Capture(Scene scene, GameObject rack)
        {
            var snap = new Snapshot();
            var inside = new HashSet<int>();
            foreach (var t in rack.GetComponentsInChildren<Transform>(true))
            {
                inside.Add(t.gameObject.GetInstanceID());
                foreach (var c in t.GetComponents<Component>())
                {
                    if (!c) throw new InvalidOperationException("Missing component in rack.");
                    inside.Add(c.GetInstanceID());
                }
            }

            foreach (var t in rack.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                var parts = new List<string>();
                parts.Add("path=" + RelativePath(t, rack.transform));
                parts.Add("go=" + go.name + "|" + go.activeSelf + "|" + go.layer + "|" + go.tag + "|" + go.isStatic);
                foreach (var c in go.GetComponents<Component>())
                {
                    parts.Add("comp=" + TypeName(c));
                    var so = new SerializedObject(c);
                    var p = so.GetIterator();
                    while (p.Next(true))
                    {
                        if (p.propertyPath.StartsWith("m_Prefab", StringComparison.Ordinal) ||
                            p.propertyPath.StartsWith("m_CorrespondingSourceObject", StringComparison.Ordinal) ||
                            p.propertyPath.StartsWith("m_GameObject", StringComparison.Ordinal) ||
                            p.propertyPath == "m_EditorClassIdentifier" ||
                            p.propertyPath.StartsWith("m_Children", StringComparison.Ordinal) ||
                            p.propertyPath == "m_RootOrder" ||
                            p.propertyPath.EndsWith(".m_FileID", StringComparison.Ordinal) ||
                            p.propertyPath.EndsWith(".m_PathID", StringComparison.Ordinal)) continue;

                        if (p.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            parts.Add(p.propertyPath + "=" + ReferenceToken(p.objectReferenceValue, inside, rack.transform));
                        }
                        else if (p.propertyType != SerializedPropertyType.Generic)
                        {
                            parts.Add(p.propertyPath + "=" + Value(p));
                        }
                    }
                }
                snap.RackObjects.Add(string.Join("\n", parts));
            }
            snap.RackObjects.Sort(StringComparer.Ordinal);

            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = t.gameObject;
                    if (inside.Contains(go.GetInstanceID())) continue;

                    snap.External.Add("go/" + go.GetInstanceID(), go.name + "|" + go.activeSelf + "|" +
                        go.layer + "|" + go.tag + "|" + go.isStatic + "|" + t.GetSiblingIndex());
                    foreach (var c in go.GetComponents<Component>())
                    {
                        if (!c) throw new InvalidOperationException("Missing scene component on " + go.name);
                        bool captureValues = c is Transform || c is Renderer || c is MeshFilter || c is Collider;
                        var so = new SerializedObject(c);
                        var p = so.GetIterator();
                        while (p.Next(true))
                        {
                            if (p.propertyPath.StartsWith("m_Prefab", StringComparison.Ordinal) ||
                                p.propertyPath.StartsWith("m_CorrespondingSourceObject", StringComparison.Ordinal) ||
                                p.propertyPath == "m_EditorClassIdentifier" ||
                                p.propertyPath.StartsWith("m_Children", StringComparison.Ordinal) ||
                                p.propertyPath == "m_RootOrder" ||
                                p.propertyPath.EndsWith(".m_FileID", StringComparison.Ordinal) ||
                                p.propertyPath.EndsWith(".m_PathID", StringComparison.Ordinal)) continue;

                            if (p.propertyType == SerializedPropertyType.ObjectReference)
                            {
                                int id = p.objectReferenceInstanceIDValue;
                                if (captureValues || inside.Contains(id))
                                    snap.External.Add(c.GetInstanceID() + "/" + p.propertyPath, ReferenceToken(p.objectReferenceValue, inside, rack.transform));
                            }
                            else if (captureValues && p.propertyType != SerializedPropertyType.Generic)
                            {
                                snap.External.Add(c.GetInstanceID() + "/" + p.propertyPath, Value(p));
                            }
                        }
                    }
                }
            return snap;
        }

        static void CompareSnapshots(Snapshot before, Snapshot after)
        {
            if (before.External.Count != after.External.Count)
                throw new InvalidOperationException("External snapshot entry count changed: " + before.External.Count + " -> " + after.External.Count);
            foreach (var entry in before.External)
            {
                if (!after.External.TryGetValue(entry.Key, out string value))
                    throw new InvalidOperationException("External scene state missing at " + entry.Key + " | before: " + entry.Value);
                if (value != entry.Value)
                    throw new InvalidOperationException("External scene state changed at " + entry.Key + " | before: " + entry.Value + " | after: " + value);
            }

            if (before.RackObjects.Count != after.RackObjects.Count)
                throw new InvalidOperationException("Rack object count changed: " + before.RackObjects.Count + " -> " + after.RackObjects.Count);
            for (int i = 0; i < before.RackObjects.Count; i++)
            {
                if (before.RackObjects[i] != after.RackObjects[i])
                    throw new InvalidOperationException("Rack object state changed at index " + i + "\nBEFORE:\n" + before.RackObjects[i] + "\nAFTER:\n" + after.RackObjects[i]);
            }
        }

        static string Value(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return p.boolValue.ToString();
                case SerializedPropertyType.Float: return p.doubleValue.ToString("R", CultureInfo.InvariantCulture);
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Enum: return p.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.ObjectReference: return p.objectReferenceInstanceIDValue.ToString();
                case SerializedPropertyType.ManagedReference:
                    throw new InvalidOperationException("Managed reference requires explicit comparison: " + p.propertyPath);
                case SerializedPropertyType.AnimationCurve:
                    var curve = p.animationCurveValue;
                    return curve == null ? "null" : curve.preWrapMode + "|" + curve.postWrapMode + "|" +
                        string.Join("|", curve.keys.Select(k => FormattableString.Invariant(
                            $"{k.time:R},{k.value:R},{k.inTangent:R},{k.outTangent:R},{k.inWeight:R},{k.outWeight:R},{(int)k.weightedMode}")));
                default:
                    if (p.hasChildren) return p.propertyType.ToString();
                    object value = p.boxedValue;
                    if (value is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
                    if (value == null) return "null";
                    if (value is UnityEngine.Color color) return color.ToString("R");
                    if (value is Vector2 v2) return v2.ToString("R");
                    if (value is Vector3 v3) return v3.ToString("R");
                    if (value is Vector4 v4) return v4.ToString("R");
                    if (value is Quaternion q) return q.ToString("R");
                    throw new InvalidOperationException("Unsupported serialized value: " + p.propertyPath + " (" + p.propertyType + ")");
            }
        }

        static string Backup(Scene scene)
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Library", "YummyBasketRackRepair",
                DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string disk = Path.Combine(dir, "original-on-disk.unity");
            File.Copy(scene.path, disk, false);
            string live = Path.Combine(dir, "in-memory.unity");
            string projectRelative = "Library/YummyBasketRackRepair/" + Path.GetFileName(dir) + "/in-memory.unity";
            if (!EditorSceneManager.SaveScene(scene, projectRelative, true) || !File.Exists(live))
                throw new IOException("Could not copy the current in-memory scene to Library. Repair aborted.");
            return dir;
        }
    }
}