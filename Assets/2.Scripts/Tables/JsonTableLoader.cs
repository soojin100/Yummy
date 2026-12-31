using System;
using UnityEngine;

namespace RainbowBridge
{
public static class JsonTableLoader
{
    [Serializable]
    private class TableFile<T>
    {
        public T[] Rows;
    }

    public static bool TryLoad<T>(string relativePath, out T[] rows)
    {
        rows = null;
        string path = DefineHelper.ResourceTablePath + relativePath;
        TextAsset asset = Resources.Load<TextAsset>(path);
        if (asset == null)
        {
            Debug.LogError($"테이블 파일을 찾을 수 없습니다. Resources/{path}.json");
            return false;
        }

        try
        {
            rows = JsonUtility.FromJson<TableFile<T>>(asset.text)?.Rows;
        }
        catch (ArgumentException exception)
        {
            Debug.LogError($"[{path}] JSON 파싱 실패. {exception.Message}");
            return false;
        }

        if (rows == null || rows.Length == 0)
        {
            Debug.LogError($"[{path}] Rows 배열이 없거나 비어 있습니다.");
            return false;
        }

        return true;
    }
}
}
