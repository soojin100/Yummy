using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yummy.EditorTools
{
    /// <summary>
    /// Creates standalone prefab assets from selected child units of existing compound prefabs.
    ///
    /// Safety rules:
    /// - Never edits or saves the source prefab.
    /// - Never opens, edits, or saves a scene.
    /// - Never overwrites an existing output asset; an existing path is skipped.
    /// - The menu logs every created and skipped asset so the operation is auditable.
    /// </summary>
    public static class PrefabChildUnitExtractor
    {
        private const string IngredientsRoot = "Assets/Prefabs/Ingredients";
        private const string StorageRoot = "Assets/Prefabs/Storage";

        private readonly struct ExtractionSpec
        {
            public readonly string SourcePath;
            public readonly string OutputFolder;
            public readonly string[] ExactNames;
            public readonly string[] PrefixNames;

            public ExtractionSpec(
                string sourcePath,
                string outputFolder,
                string[] exactNames,
                string[] prefixNames)
            {
                SourcePath = sourcePath;
                OutputFolder = outputFolder;
                ExactNames = exactNames ?? Array.Empty<string>();
                PrefixNames = prefixNames ?? Array.Empty<string>();
            }
        }

        [MenuItem("Tools/Yummy/Prefabs/Extract Ingredient Units (No Overwrite)")]
        private static void ExtractIngredientUnits()
        {
            var specs = new[]
            {
                IngredientSpec("Ambient Ingredients.prefab"),
                IngredientSpec("Chilled Ingredients.prefab"),
                IngredientSpec("Frozen Ingredients.prefab")
            };

            Extract(specs);
        }

        [MenuItem("Tools/Yummy/Prefabs/Extract Basket Units (No Overwrite)")]
        private static void ExtractBasketUnits()
        {
            var source = Path.Combine(StorageRoot, "Basket Rack.prefab").Replace('\\', '/');
            var output = Path.Combine(StorageRoot, "Parts", "Basket Rack").Replace('\\', '/');
            Extract(new[]
            {
                new ExtractionSpec(
                    source,
                    output,
                    new[] { "Basket 1", "Basket 2", "Basket 3" },
                    Array.Empty<string>())
            });
        }

        [MenuItem("Tools/Yummy/Prefabs/Extract All Child Units (No Overwrite)")]
        private static void ExtractAllUnits()
        {
            ExtractIngredientUnits();
            ExtractBasketUnits();
        }

        private static ExtractionSpec IngredientSpec(string fileName)
        {
            var source = Path.Combine(IngredientsRoot, fileName).Replace('\\', '/');
            var sourceName = Path.GetFileNameWithoutExtension(fileName);
            var output = Path.Combine(IngredientsRoot, "Parts", sourceName).Replace('\\', '/');
            return new ExtractionSpec(
                source,
                output,
                new[] { "Shelf" },
                new[] { "Ingredient Slot" });
        }

        private static void Extract(IReadOnlyList<ExtractionSpec> specs)
        {
            var created = 0;
            var skipped = 0;
            var missing = 0;
            var failed = 0;

            try
            {
                foreach (var spec in specs)
                {
                    if (!File.Exists(ToAbsolutePath(spec.SourcePath)))
                    {
                        missing++;
                        Debug.LogWarning($"[PrefabChildUnitExtractor] Source not found; skipped: {spec.SourcePath}");
                        continue;
                    }

                    var contentsRoot = PrefabUtility.LoadPrefabContents(spec.SourcePath);
                    if (contentsRoot == null)
                    {
                        failed++;
                        Debug.LogError($"[PrefabChildUnitExtractor] Could not load source: {spec.SourcePath}");
                        continue;
                    }

                    try
                    {
                        EnsureFolder(spec.OutputFolder);
                        var matches = FindMatches(contentsRoot.transform, spec);
                        var perNameIndex = new Dictionary<string, int>(StringComparer.Ordinal);

                        foreach (var match in matches)
                        {
                            var baseName = SanitizeFileName(match.name);
                            if (!perNameIndex.TryGetValue(baseName, out var index))
                                index = 0;
                            index++;
                            perNameIndex[baseName] = index;

                            var fileName = $"{Path.GetFileNameWithoutExtension(spec.SourcePath)}__{baseName}_{index:00}.prefab";
                            var outputPath = Path.Combine(spec.OutputFolder, fileName).Replace('\\', '/');

                            // Existing output is intentionally skipped. GenerateUniqueAssetPath is not
                            // used because silently creating a differently named duplicate is ambiguous.
                            if (File.Exists(ToAbsolutePath(outputPath)))
                            {
                                skipped++;
                                Debug.Log($"[PrefabChildUnitExtractor] SKIP existing (no overwrite): {outputPath}");
                                continue;
                            }

                            var clone = UnityEngine.Object.Instantiate(match.gameObject);
                            clone.name = Path.GetFileNameWithoutExtension(fileName);
                            try
                            {
                                var success = false;
                                PrefabUtility.SaveAsPrefabAsset(clone, outputPath, out success);
                                if (!success)
                                {
                                    failed++;
                                    Debug.LogError($"[PrefabChildUnitExtractor] Save failed: {outputPath}");
                                }
                                else
                                {
                                    created++;
                                    Debug.Log($"[PrefabChildUnitExtractor] CREATED: {outputPath} (from {match.name})");
                                }
                            }
                            finally
                            {
                                UnityEngine.Object.DestroyImmediate(clone);
                            }
                        }
                    }
                    finally
                    {
                        // Closing without saving guarantees the source prefab remains unchanged.
                        PrefabUtility.UnloadPrefabContents(contentsRoot);
                    }
                }
            }
            catch (Exception exception)
            {
                failed++;
                Debug.LogException(exception);
            }
            finally
            {
                AssetDatabase.Refresh();
                Debug.Log(
                    $"[PrefabChildUnitExtractor] Finished. Created: {created}, " +
                    $"Skipped existing: {skipped}, Missing sources: {missing}, Failed: {failed}. " +
                    "No scene was opened or saved.");
            }
        }

        private static List<Transform> FindMatches(Transform root, ExtractionSpec spec)
        {
            var results = new List<Transform>();
            var all = root.GetComponentsInChildren<Transform>(true);
            foreach (var candidate in all)
            {
                if (candidate == root.transform || !Matches(candidate.name, spec))
                    continue;
                results.Add(candidate);
            }

            // Stable hierarchy order makes generated names deterministic between runs.
            results.Sort((left, right) => string.CompareOrdinal(GetHierarchyPath(left), GetHierarchyPath(right)));
            return results;
        }

        private static bool Matches(string candidateName, ExtractionSpec spec)
        {
            foreach (var exact in spec.ExactNames)
            {
                if (string.Equals(candidateName, exact, StringComparison.Ordinal))
                    return true;
            }

            foreach (var prefix in spec.PrefixNames)
            {
                if (candidateName.StartsWith(prefix, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static string GetHierarchyPath(Transform transform)
        {
            var parts = new Stack<string>();
            for (var current = transform; current != null; current = current.parent)
                parts.Push(current.name);
            return string.Join("/", parts);
        }

        private static string SanitizeFileName(string value)
        {
            foreach (var invalid in Path.GetInvalidFileNameChars())
                value = value.Replace(invalid, '_');
            return value.Trim();
        }

        private static string ToAbsolutePath(string projectRelativePath)
        {
            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot))
                throw new InvalidOperationException("Could not resolve the Unity project root.");
            return Path.Combine(projectRoot, projectRelativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static void EnsureFolder(string folder)
        {
            var normalized = folder.Replace('\\', '/').TrimEnd('/');
            var segments = normalized.Split('/');
            if (segments.Length == 0 || !string.Equals(segments[0], "Assets", StringComparison.Ordinal))
                throw new InvalidOperationException($"Output folder must be inside Assets: {folder}");

            var current = segments[0];
            for (var i = 1; i < segments.Length; i++)
            {
                var next = $"{current}/{segments[i]}";
                    // Unity 6 editor reference assemblies in this project do not expose
                    // AssetDatabase.IsValidFolder consistently; the filesystem check is
                    // deterministic for an Assets subfolder we are about to create.
                    if (!Directory.Exists(Path.GetFullPath(next)))
                {
                    var createdGuid = AssetDatabase.CreateFolder(current, segments[i]);
                    if (string.IsNullOrEmpty(createdGuid))
                        throw new IOException($"Could not create output folder: {next}");
                }
                current = next;
            }
        }
    }
}
