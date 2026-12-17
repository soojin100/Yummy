#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace RainbowBridge.Editor
{
    public static class PortraitGameViewSetup
    {
        private const string SizeName = "Prototype Portrait 720x1280";

        [MenuItem("Prototype/Set Game View/Portrait 720x1280")]
        public static void SetPortraitGameView()
        {
            var assembly = typeof(EditorWindow).Assembly;
            var gameViewSizesType = assembly.GetType("UnityEditor.GameViewSizes");
            var gameViewSizeType = assembly.GetType("UnityEditor.GameViewSize");
            var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType");
            if (gameViewSizesType == null || gameViewSizeType == null || groupType == null)
            {
                Debug.LogError("Game View 내부 API를 찾지 못했습니다.");
                return;
            }

            var androidGroup = Enum.Parse(groupType, "Android");
            var getGroup = gameViewSizesType.GetMethod("GetGroup", BindingFlags.Public | BindingFlags.Static);
            var group = getGroup?.Invoke(null, new[] { androidGroup });
            if (group == null)
            {
                Debug.LogError("Android Game View 그룹을 찾지 못했습니다.");
                return;
            }

            var getBuiltinCount = group.GetType().GetMethod("GetBuiltinCount");
            var getCustomCount = group.GetType().GetMethod("GetCustomCount");
            var getGameViewSize = group.GetType().GetMethod("GetGameViewSize", new[] { typeof(int) });
            var sizeIndex = -1;
            var total = (int)(getBuiltinCount?.Invoke(group, null) ?? 0) + (int)(getCustomCount?.Invoke(group, null) ?? 0);
            for (var i = 0; i < total; i++)
            {
                var size = getGameViewSize?.Invoke(group, new object[] { i });
                var name = size?.GetType().GetProperty("baseText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(size) as string;
                if (name == SizeName)
                {
                    sizeIndex = i;
                    break;
                }
            }

            if (sizeIndex < 0)
            {
                var constructor = gameViewSizeType.GetConstructor(new[] { typeof(int), typeof(int), typeof(int), typeof(string) });
                var fixedResolution = 1;
                var newSize = constructor?.Invoke(new object[] { fixedResolution, 720, 1280, SizeName });
                group.GetType().GetMethod("AddCustomSize")?.Invoke(group, new[] { newSize });
                sizeIndex = (int)(getBuiltinCount?.Invoke(group, null) ?? 0) + (int)(getCustomCount?.Invoke(group, null) ?? 1) - 1;
            }

            var gameView = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .FirstOrDefault(window => window.GetType().FullName == "UnityEditor.GameView");
            if (gameView == null)
            {
                Debug.LogWarning("Game View 창을 먼저 열어주세요.");
                return;
            }

            var callback = gameView.GetType().GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            callback?.Invoke(gameView, new object[] { sizeIndex });
            gameView.Repaint();
            Debug.Log($"Game View를 {SizeName}으로 설정했습니다.");
        }
    }
}
#endif
