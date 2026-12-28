#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Oisiku.Boxes.EditorTools
{
    // 편집모드 전용: BoxBarUI의 HUD를 Shop Canvas에 실제 자식으로 구워 넣고 씬을 저장한다.
    // 목적: 편집모드 하이어라키 = Play 결과(런타임 생성으로 "디버깅하면 UI가 달라짐" 문제 해소).
    public static class YummyHudBuilder
    {
        [MenuItem("Tools/Yummy/Build HUD Into Shop Canvas")]
        public static void Build()
        {
            var bui = Object.FindFirstObjectByType<BoxBarUI>(FindObjectsInactive.Include);
            if (!bui) { Debug.LogError("[YummyHudBuilder] 씬에서 BoxBarUI를 찾지 못했습니다."); return; }
            if (!bui.canvas) { Debug.LogError("[YummyHudBuilder] BoxBarUI.canvas가 비어 있습니다(인스펙터 확인)."); return; }

            Undo.RegisterFullObjectHierarchyUndo(bui.canvas.gameObject, "Build Yummy HUD");
            bui.EditorAuthorHud();
            EditorUtility.SetDirty(bui);
            EditorUtility.SetDirty(bui.canvas.gameObject);

            var scene = bui.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[YummyHudBuilder] HUD를 Shop Canvas에 author하고 씬을 저장했습니다: " + scene.path);
        }
    }
}
#endif
