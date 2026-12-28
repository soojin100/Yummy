using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes.EditorTools
{
    // 씬에 박힌 그람 placeholder 텍스트(예: "쌀가루 1,800g", "(g)")를 전부 비운다(정보 과다 제거).
    // 런타임에 코드가 채우는 라벨은 다시 세팅되므로 비워도 안전하다.
    public static class GramTextStripper
    {
        static readonly Regex Gram = new Regex(@"\d[\d.,]*\s*g\b|\(g\)");

        [MenuItem("Tools/Yummy/Strip Gram Text")]
        public static void Strip()
        {
            int n = 0;
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(t.text) && Gram.IsMatch(t.text)) { t.text = ""; EditorUtility.SetDirty(t); n++; }
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(t.text) && Gram.IsMatch(t.text)) { t.text = ""; EditorUtility.SetDirty(t); n++; }

            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[GramStrip] 그람 텍스트 {n}개 제거 후 씬 저장");
        }
    }
}
