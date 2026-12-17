#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RainbowBridge
{
    public static class PrototypeScreenshot
    {
        private static int _frames;

        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/1.Scenes/SampleScene.unity");
            _frames = 0;
            EditorApplication.isPlaying = true;
            EditorApplication.update -= CaptureAfterPlayStarts;
            EditorApplication.update += CaptureAfterPlayStarts;
        }

        private static void CaptureAfterPlayStarts()
        {
            if (!EditorApplication.isPlaying) return;
            if (++_frames < 90) return;

            var output = Path.GetFullPath("PrototypeUI-Capture.png");
            ScreenCapture.CaptureScreenshot(output, 1);
            Debug.Log($"PROTOTYPE_CAPTURE={output}");
            EditorApplication.update -= CaptureAfterPlayStarts;
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(0);
        }
    }
}
#endif
