using UnityEditor;
using UnityEngine;

namespace Oisiku.Boxes
{
    [CustomEditor(typeof(FurnitureAccess))]
    public sealed class FurnitureAccessEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var zones=serializedObject.FindProperty("zones");
            EditorGUILayout.HelpBox("가구 기준 거리 (m)  ·  하늘색 테두리는 배치 금지 영역, 노란 점은 접근 위치입니다.",MessageType.Info);
            for(int i=0;i<zones.arraySize;i++)
            {
                var zone=zones.GetArrayElementAtIndex(i);
                EditorGUILayout.LabelField(zone.FindPropertyRelative("name").stringValue,EditorStyles.boldLabel);
                var location=zone.FindPropertyRelative("localXZ");
                var size=zone.FindPropertyRelative("size");
                EditorGUILayout.PropertyField(location.FindPropertyRelative("x"),new GUIContent("접근 위치 X (좌우)"));
                EditorGUILayout.PropertyField(location.FindPropertyRelative("y"),new GUIContent("접근 위치 Z (앞뒤)"));
                EditorGUILayout.PropertyField(size.FindPropertyRelative("x"),new GUIContent("금지 영역 폭"));
                EditorGUILayout.PropertyField(size.FindPropertyRelative("y"),new GUIContent("금지 영역 깊이"));
                EditorGUILayout.Space();
            }
            if(((FurnitureAccess)target).TryGetComponent<TakeoutCounter>(out _))
                EditorGUILayout.HelpBox("대기줄 깊이는 한 사람 기준입니다. 줄의 전체 길이는 계산대의 Max Guests와 Spacing에 따라 늘어납니다.",MessageType.None);
            if(serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
        }
    }
}
