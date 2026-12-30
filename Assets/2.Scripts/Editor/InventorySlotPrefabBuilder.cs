using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Yummy.EditorTools
{
    public static class InventorySlotPrefabBuilder
    {
        const string InventoryPath = "Assets/Prefabs/UI/Inventory.prefab";
        const string SlotPath = "Assets/Prefabs/UI/InventorySlot.prefab";

        [MenuItem("Tools/Yummy/Prefabs/Convert Inventory Slots to Shared Prefab")]
        public static void Convert()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SlotPath))
            {
                Debug.LogError($"[InventorySlotPrefabBuilder] 이미 존재하는 프리팹은 덮어쓰지 않습니다: {SlotPath}");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(InventoryPath);
            if (!root) { Debug.LogError("[InventorySlotPrefabBuilder] Inventory.prefab 로드 실패"); return; }
            try
            {
                var inventory = FindDirect(root.transform, "Inventory") ?? root.transform;
                var source = FindDirect(inventory, "Slot 1");
                if (!source) { Debug.LogError("[InventorySlotPrefabBuilder] Slot 1을 찾지 못했습니다."); return; }

                var slotClone = UnityEngine.Object.Instantiate(source.gameObject);
                slotClone.name = "InventorySlot";
                var slotAsset = PrefabUtility.SaveAsPrefabAsset(slotClone, SlotPath, out var created);
                if (!slotAsset || !created)
                {
                    Debug.LogError("[InventorySlotPrefabBuilder] InventorySlot.prefab 저장 실패");
                    UnityEngine.Object.DestroyImmediate(slotClone);
                    return;
                }
                UnityEngine.Object.DestroyImmediate(slotClone);
                AssetDatabase.ImportAsset(SlotPath, ImportAssetOptions.ForceSynchronousImport);
                var slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPath);
                if (!slotPrefab) { Debug.LogError("[InventorySlotPrefabBuilder] 생성된 프리팹을 다시 읽지 못했습니다."); return; }

                var slots = new List<Transform>();
                foreach (Transform child in inventory)
                    if (child.name.StartsWith("Slot ", StringComparison.Ordinal)) slots.Add(child);
                slots.Sort((a,b) => string.CompareOrdinal(a.name,b.name));
                if (slots.Count != 5)
                {
                    Debug.LogError($"[InventorySlotPrefabBuilder] 슬롯 수가 5개가 아닙니다: {slots.Count}");
                    return;
                }

                for (int i=0; i<slots.Count; i++)
                {
                    var old = slots[i];
                    var oldRect = old as RectTransform;
                    var sibling = old.GetSiblingIndex();
                    var replacement = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, inventory);
                    replacement.name = old.name;
                    replacement.transform.SetSiblingIndex(sibling);
                    CopyRect(oldRect, replacement.GetComponent<RectTransform>());
                    SetKeyLabel(replacement.transform, i+1);
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                }

                var inventoryAsset = PrefabUtility.SaveAsPrefabAsset(root, InventoryPath, out var saved);
                if (!inventoryAsset || !saved) Debug.LogError("[InventorySlotPrefabBuilder] Inventory.prefab 저장 실패");
                else Debug.Log("[InventorySlotPrefabBuilder] Slot 1~5를 InventorySlot.prefab 인스턴스로 교체했습니다.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/Yummy/Prefabs/Refresh Shared Inventory Slot Labels")]
        public static void RefreshLabels()
        {
            var root=PrefabUtility.LoadPrefabContents(InventoryPath);
            if(!root){Debug.LogError("[InventorySlotPrefabBuilder] Inventory.prefab 로드 실패");return;}
            try
            {
                var inventory=FindDirect(root.transform,"Inventory") ?? root.transform;
                var slots=new List<Transform>();
                foreach(Transform child in inventory)
                    if(child.name.StartsWith("Slot ",StringComparison.Ordinal)) slots.Add(child);
                slots.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
                for(int i=0;i<slots.Count;i++) SetKeyLabel(slots[i],i+1);
                PrefabUtility.SaveAsPrefabAsset(root,InventoryPath,out var saved);
                Debug.Log(saved ? "[InventorySlotPrefabBuilder] 공유 슬롯 키 라벨을 1~5로 갱신했습니다." : "[InventorySlotPrefabBuilder] Inventory.prefab 저장 실패");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.Refresh();
        }

        static Transform FindDirect(Transform root, string name)
        {
            foreach (Transform child in root) if (child.name == name) return child;
            return null;
        }

        static void CopyRect(RectTransform from, RectTransform to)
        {
            if (!from || !to) return;
            to.anchorMin=from.anchorMin; to.anchorMax=from.anchorMax;
            to.anchoredPosition=from.anchoredPosition; to.sizeDelta=from.sizeDelta;
            to.pivot=from.pivot; to.localRotation=from.localRotation; to.localScale=from.localScale;
        }

        static void SetKeyLabel(Transform slot,int number)
        {
            foreach(Transform child in slot)
            {
                if(!child.name.StartsWith("KeyNumber",StringComparison.Ordinal)) continue;
                var text=child.GetComponent<Text>();
                if(text){text.text=number.ToString(); PrefabUtility.RecordPrefabInstancePropertyModifications(text);}
                return;
            }
        }
    }
}
