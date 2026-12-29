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

            // Require an unambiguous, ordered hierarchy and component layout before conversion.
            ValidateTopology(rack.transform, asset.transform, "Basket Rack");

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
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(rack) ||
                    PrefabUtility.GetCorrespondingObjectFromSource(rack) != asset)
                    throw new InvalidOperationException("Conversion did not establish the requested link.");

                var after = Capture(scene, rack);
                if (before.Count != after.Count)
                    throw new InvalidOperationException("Scene snapshot entry count changed.");
                foreach (var entry in before)
                    if (!after.TryGetValue(entry.Key, out string value) || value != entry.Value)
                        throw new InvalidOperationException("Serialized scene state changed at " + entry.Key);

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
            // The scene is already on disk. Reporting or undo bookkeeping must
            // never revert the in-memory conversion after a successful save.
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
                // The same source owns this subtree. Capture still compares all
                // effective values, references and nested overrides after conversion.
                return;
            }
            if (scene.childCount != asset.childCount)
                throw new InvalidOperationException("Hierarchy mismatch at " + path);
            var sceneTypes = scene.GetComponents<Component>().Select(TypeName).ToArray();
            var assetTypes = asset.GetComponents<Component>().Select(TypeName).ToArray();
            if (sceneTypes.Contains("<missing>") || !sceneTypes.SequenceEqual(assetTypes))
                throw new InvalidOperationException("Component layout mismatch at " + path);
            // ByHierarchy cannot reliably match repeated sibling names.
            var children = Enumerable.Range(0, scene.childCount).Select(scene.GetChild).ToArray();
            var duplicate = children.GroupBy(t => t.name).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                throw new InvalidOperationException("Ambiguous duplicate sibling at " + path + "/" + duplicate.Key);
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

        static string ReferenceIdentity(Object value)
        {
            if (!value) return "null";
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out string guid, out long fileId))
                return guid + ":" + fileId.ToString(CultureInfo.InvariantCulture);
            return "scene:" + value.GetInstanceID().ToString(CultureInfo.InvariantCulture);
        }

        static Dictionary<string, string> Capture(Scene scene, GameObject rack)
        {
            var result = new Dictionary<string, string>();
            var inside = new HashSet<int>();
            foreach (var t in rack.GetComponentsInChildren<Transform>(true))
            {
                inside.Add(t.gameObject.GetInstanceID());
                if (t != rack.transform && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                {
                    string source = PrefabSource(t.gameObject);
                    var mods = PrefabUtility.GetPropertyModifications(t.gameObject) ?? Array.Empty<PropertyModification>();
                    var entries = mods.Select(m => ReferenceIdentity(m.target) + "|" +
                        m.propertyPath + "|" + m.value + "|" + ReferenceIdentity(m.objectReference))
                        .OrderBy(s => s, StringComparer.Ordinal);
                    result.Add("nested/" + t.gameObject.GetInstanceID(), source + "\n" + string.Join("\n", entries));
                }
                foreach (var c in t.GetComponents<Component>())
                {
                    if (!c) throw new InvalidOperationException("Missing component in rack.");
                    inside.Add(c.GetInstanceID());
                }
            }

            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                bool local = inside.Contains(go.GetInstanceID());
                result.Add("go/" + go.GetInstanceID(), go.name + "|" + go.activeSelf + "|" +
                    go.layer + "|" + go.tag + "|" + go.isStatic + "|" + t.GetSiblingIndex());
                foreach (var c in go.GetComponents<Component>())
                {
                    if (!c) throw new InvalidOperationException("Missing scene component on " + go.name);
                    bool captureValues = local || c is Transform || c is Renderer || c is MeshFilter || c is Collider;
                    var so = new SerializedObject(c);
                    var p = so.GetIterator();
                    while (p.Next(true))
                    {
                        // Unity's prefab bookkeeping changes during conversion.
                        if (p.propertyPath.StartsWith("m_Prefab", StringComparison.Ordinal) ||
                            p.propertyPath == "m_CorrespondingSourceObject" ||
                            p.propertyPath == "m_EditorClassIdentifier") continue;

                        if (p.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            int id = p.objectReferenceInstanceIDValue;
                            if (captureValues || inside.Contains(id))
                                result.Add(c.GetInstanceID() + "/" + p.propertyPath, "ref:" + id);
                        }
                        else if (captureValues && p.propertyType != SerializedPropertyType.Generic)
                        {
                            result.Add(c.GetInstanceID() + "/" + p.propertyPath, Value(p));
                        }
                    }
                }
            }
            return result;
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
                    // Child properties are traversed as well. Reject unknown leaf types.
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
