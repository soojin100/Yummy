// 추가: CookingScene 직접 조리 시험 전용 코드 (기존 매장 시스템과 분리).
using UnityEngine;
using System;
using System.Collections.Generic;

namespace RainbowBridge.CookingExam
{
    public sealed class CookingStageView : MonoBehaviour
    {
        public Transform Tools, Ingredients, Effects;
        public CookingCameraController Rig;
        public GameObject[] Models;
        private Transform _tool, _handle, _piece;
        private string _source;
        private readonly List<Transform> _marks = new();
        private readonly List<GameObject> _spawned = new();
        private readonly List<(Material material, Color original)> _colors = new();
        public bool PieceHit { get; private set; }
        public Vector2 PiecePosition => new(_piece.localPosition.x, _piece.localPosition.z);
        private const float Surface = .52f;

        public bool Has(string key) => Array.Exists(Models, p => p && p.name == key);
        private Transform Spawn(string key, Transform parent)
        {
            var prefab = Array.Find(Models, p => p && p.name == key);
            var instance = Instantiate(prefab, parent, false);
            _spawned.Add(instance);
            return instance.transform;
        }
        private void OnDestroy()
        {
            foreach (var color in _colors) Destroy(color.material);
        }
        public void Clear()
        {
            foreach (var color in _colors) Destroy(color.material);
            _colors.Clear();
            foreach (var obj in _spawned)
            {
                obj.SetActive(false);
                Destroy(obj);
            }
            _marks.Clear();
            _spawned.Clear();
        }
        public void Show(GameRow row)
        {
            Clear();
            Rig.Aim(row.cameraPoint);
            _tool = Spawn(row.toolPrefabKey, Tools);
            _handle = _tool.Find("ModelRoot/Handle");
            _source = row.ingredientPrefabKey;
            _piece = Spawn(_source, Ingredients);
            _piece.localPosition = Vector3.up * Surface;
            if (row.Kind == GameKind.Timing || row.Kind == GameKind.Mixing)
                foreach (var renderer in _piece.GetComponentsInChildren<Renderer>())
                {
                    var material = renderer.material;
                    _colors.Add((material, material.color));
                }
            Physics.SyncTransforms();
        }
        public void Dish(string key)
        {
            Clear();
            Spawn(key, Ingredients);
        }
        public Vector2 Project(Vector2 screen)
        {
            var ray = Rig.Lens.ScreenPointToRay(screen);
            var plane = new Plane(transform.up, transform.position + transform.up * Surface);
            plane.Raycast(ray, out float d);
            var p = transform.InverseTransformPoint(ray.GetPoint(d));
            return new Vector2(p.x, p.z);
        }
        public bool Hit(Vector2 screen)
        {
            PieceHit = false;
            bool tool = false;
            Physics.SyncTransforms();
            foreach (var hit in Physics.RaycastAll(Rig.Lens.ScreenPointToRay(screen)))
            {
                PieceHit |= hit.transform.IsChildOf(_piece);
                tool |= hit.transform.IsChildOf(_handle ? _handle : _tool);
            }
            return tool;
        }
        public void Pour(float progress, bool held)
        {
            float size = Mathf.Clamp(Mathf.Sqrt(progress), .04f, 1.3f);
            _piece.localScale = new Vector3(size, size, size);
            if (_handle) _handle.localRotation = Quaternion.Euler(0, 0, held ? 65 : 0);
        }
        public void Stir(Vector2 p, float progress)
        {
            if (_handle) _handle.localPosition = new Vector3(p.x, Surface, p.y);
            _piece.localRotation = Quaternion.Euler(0, progress * 360, 0);
            Heat(progress * .35f);
        }
        // 추가: 반죽에서 노릇한 색을 거쳐 과하게 익는 과정을 목표 시간에 맞춘다.
        public void Brown(float progress)
        {
            foreach (var color in _colors)
                color.material.color = progress <= 1f
                    ? Color.Lerp(new Color(1f,.94f,.79f), color.original, progress)
                    : Color.Lerp(color.original, new Color(.23f,.09f,.04f), progress - 1f);
        }

        public void Heat(float progress)
        {
            foreach (var color in _colors)
                color.material.color = Color.Lerp(color.original, new Color(.28f,.09f,.035f), progress * .55f);
        }
        public void Animate(FinishMotion motion, float t)
        {
            if (motion == FinishMotion.Flip)
            {
                float lift = 4 * t * (1 - t);
                _piece.localPosition = Vector3.up * (Surface + lift * 1.7f);
                _piece.localRotation = Quaternion.Euler(180 * t, 0, 0);
                if (_handle) _handle.localRotation = Quaternion.Euler(-30 * lift, 0, 0);
            }
            if (motion == FinishMotion.Slide)
                _piece.localPosition = new Vector3(0, Surface, -2 * Mathf.SmoothStep(0,1,t));
        }
        public void Mark(Vector2 p, float radius)
        {
            // Keep the food underneath each topping aligned with the table-defined targets.
            var template = _tool.Find("ModelRoot/TargetBase");
            if (template)
            {
                template.gameObject.SetActive(false);
                var food = Instantiate(template, template.parent, false);
                food.localPosition = new Vector3(p.x, template.localPosition.y, p.y);
                food.gameObject.SetActive(true);
            }
            var mark = Spawn("Target", Effects);
            mark.localPosition = new Vector3(p.x, Surface, p.y);
            mark.localScale = new Vector3(radius, 1, radius);
            _marks.Add(mark);
        }
        public void MovePiece(Vector2 p) => _piece.localPosition = new Vector3(p.x, Surface, p.y);
        public void ResetPiece()
        {
            MovePiece(new Vector2(0, -2.35f));
            _piece.localScale = Vector3.one;
        }
        public void Shape(float ratio)
        {
            float width = Mathf.Clamp(.5f + ratio * .5f,.5f,1.45f);
            _piece.localScale = new Vector3(width, Mathf.Max(.25f, 1 - ratio * .65f), width);
        }
        public void Place(int index, bool more)
        {
            _marks[index].gameObject.SetActive(false);
            _marks.RemoveAt(index);
            if (!more) return;
            _piece = Spawn(_source, Ingredients);
            ResetPiece();
        }
    }
}
