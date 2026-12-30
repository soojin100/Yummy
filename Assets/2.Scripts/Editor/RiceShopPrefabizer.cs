using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RainbowBridge.EditorTools
{
    /// <summary>
    /// Converts the authored RiceShopScene hierarchy to prefab instances without
    /// rebuilding or replacing the current objects. Existing prefab assets are
    /// never overwritten; RiceShop-specific assets are created in a separate folder.
    /// </summary>
    public static class RiceShopPrefabizer
    {
        const string ScenePath = "Assets/1.Scenes/RiceShopScene.unity";
        const string UiFolder = "Assets/Prefabs/UI/RiceShop";
        const string PlayerFolder = "Assets/Prefabs/Players/RiceShop";

        [MenuItem("Tools/Yummy/Prefabs/Prefabize RiceShop UI and Player")]
        public static void PrefabizeAll()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("RiceShop 프리팹화", "RiceShopScene을 열어 둔 상태에서 실행하세요.", "확인");
                return;
            }

            EnsureFolder(UiFolder);
            EnsureFolder(PlayerFolder);

            // Leaf components first, then their containing canvases. This creates
            // intentional nested prefab instances instead of one monolithic blob.
            SaveAndConnect("UI/RiceShopCanvas/StoreUI/Yummy Currency/Currency", UiFolder + "/Currency.prefab");
            SaveAndConnect("UI/RiceShopCanvas/StoreUI/Reputation", UiFolder + "/Reputation.prefab");
            SaveAndConnect("UI/RiceShopCanvas/StoreUI/Yummy Grid Eye", UiFolder + "/Grid.prefab");
            SaveAndConnect("UI/RiceShopCanvas/StoreUI", UiFolder + "/StoreUI.prefab");
            SaveAndConnect("UI/RiceShopCanvas/KitchenUI", UiFolder + "/KitchenUI.prefab");
            SaveAndConnect("UI/RiceShopCanvas", UiFolder + "/RiceShopCanvas.prefab");
            SaveAndConnect("Actors/Player", PlayerFolder + "/RiceShopPlayer.prefab");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RiceShopPrefabizer] Currency, Reputation, Grid, StoreUI, KitchenUI, RiceShopCanvas, Player를 현재 씬 상태 그대로 프리팹 인스턴스로 연결했습니다.");
        }

        static void SaveAndConnect(string hierarchyPath, string assetPath)
        {
            var go = GameObject.Find(hierarchyPath);
            if (!go)
            {
                Debug.LogError("[RiceShopPrefabizer] 대상을 찾지 못했습니다: " + hierarchyPath);
                return;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(go))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (source)
                {
                    Debug.Log("[RiceShopPrefabizer] 이미 프리팹 인스턴스라 유지합니다: " + hierarchyPath);
                    return;
                }
            }

            if (File.Exists(assetPath))
            {
                Debug.LogError("[RiceShopPrefabizer] 기존 파일을 덮어쓰지 않고 중단했습니다: " + assetPath);
                return;
            }

            var asset = PrefabUtility.SaveAsPrefabAssetAndConnect(go, assetPath, InteractionMode.UserAction);
            if (!asset)
                Debug.LogError("[RiceShopPrefabizer] 프리팹 생성 실패: " + hierarchyPath);
            else
                Debug.Log("[RiceShopPrefabizer] 연결 완료: " + hierarchyPath + " -> " + assetPath);
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            var name = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
