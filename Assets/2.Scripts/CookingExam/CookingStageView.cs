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
        private Vector3 _pieceScale;

        // 추가: 완성 접시에 포함된 재료를 직접 집어 옮길 수 있도록 지원한다.
        public bool HasIngredient(GameRow row)
        {
            if (Has(row.ingredientPrefabKey)) return true;
            var tool = Array.Find(Models, p => p && p.name == row.toolPrefabKey);
            return row.requiredCount == 1 && row.Kind == GameKind.Placement && tool &&
                tool.transform.Find("ModelRoot/" + row.ingredientPrefabKey);
        }
        private readonly List<Transform> _marks = new();
        private readonly List<GameObject> _spawned = new();
        private readonly List<(Material material, Color original)> _colors = new();
        public bool PieceHit { get; private set; }
        public Vector2 PiecePosition => new(_piece.localPosition.x, _piece.localPosition.z);
        private float _surface;
        private GameRow _game;
        private Vector3 _handleStart;
        private Quaternion _handleRotation;

        public bool Has(string key) => Array.Exists(Models, p => p && p.name == key);
        private Transform Spawn(string key, Transform parent)
        {
            var prefab = Array.Find(Models, p => p && p.name == key);
            var instance = Instantiate(prefab, parent, false);
            _spawned.Add(instance);
            return instance.transform;
        }
        private void OnDestroy() => ReleaseMaterials();

        private void ReleaseMaterials()
        {
            foreach (var color in _colors) Destroy(color.material);
            _colors.Clear();
        }

        public void Clear()
        {
            ReleaseMaterials();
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
            _game = row;
            _surface = row.surfaceHeight;
            Rig.Aim(row.cameraPoint);
            _tool = Spawn(row.toolPrefabKey, Tools);
            _handle = _tool.Find("ModelRoot/Handle");
            if (_handle)
            {
                _handleStart = _handle.localPosition;
                _handleRotation = _handle.localRotation;
            }
            _source = row.ingredientPrefabKey;
            _piece = _tool.Find("ModelRoot/" + _source);
            if (_piece)
            {
                _piece.SetParent(Ingredients, false);
                _spawned.Add(_piece.gameObject);
            }
            else _piece = Spawn(_source, Ingredients);
            _pieceScale = _piece.localScale;
            _piece.localPosition = Vector3.up * _surface;
            if (row.Kind == GameKind.Timing || row.Kind == GameKind.Mixing)
                foreach (var renderer in _piece.GetComponentsInChildren<Renderer>())
                {
                    var material = renderer.material;
                    _colors.Add((material, material.color));
                }
            Physics.SyncTransforms();
        }
        public void Dish()
        {
            // 완성 접시에 직접 올린 토핑은 유지하고 미배치 재료와 안내 표시만 숨긴다.
            if (_game.Kind == GameKind.Placement && _game.toolPrefabKey == _game.finishedPrefabKey)
            {
                if (_marks.Count > 0) _piece.gameObject.SetActive(false);
                foreach (var mark in _marks) mark.gameObject.SetActive(false);
                return;
            }
            Clear();
            Spawn(_game.finishedPrefabKey, Ingredients);
        }
        public Vector2 Project(Vector2 screen)
        {
            var ray = Rig.Lens.ScreenPointToRay(screen);
            var plane = new Plane(transform.up, transform.position + transform.up * _surface);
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
        // 추가: 모든 도구의 위치와 각도는 프리팹의 최초 자세를 기준으로 계산한다.
        private void Pose(Vector3 offset, Vector3 angles)
        {
            if (!_handle) return;
            _handle.localPosition = _handleStart + offset;
            _handle.localRotation = _handleRotation * Quaternion.Euler(angles);
        }

        public void Pour(float progress, bool held)
        {
            _piece.localScale = Vector3.one * Mathf.Clamp(Mathf.Sqrt(progress), .04f, 1.3f);
            if (held) Pose(new Vector3(-.38f,.16f,.32f), new Vector3(0,0,65));
            else Pose(Vector3.zero, Vector3.zero);
        }

        public void Stir(Vector2 p, float progress)
        {
            Pose(new Vector3(p.x, _surface, p.y) - _handleStart, new Vector3(p.y * 9,0,-p.x * 9));
            _piece.localRotation = Quaternion.Euler(0, Mathf.Atan2(p.x,p.y) * Mathf.Rad2Deg, 0);
            Tint(progress * .35f);
        }

        public void Tint(float progress)
        {
            bool flip = _game.Motion == FinishMotion.Flip;
            foreach (var color in _colors)
            {
                if (flip && progress <= 1)
                    color.material.color = Color.Lerp(new Color(1f,.94f,.79f), color.original, progress);
                else
                    color.material.color = Color.Lerp(color.original, new Color(.28f,.09f,.035f),
                        flip ? progress - 1f : progress * .55f);
            }
        }

        public System.Collections.IEnumerator PlayFinish(FinishMotion motion, float duration)
        {
            Action<float> animate;
            switch (motion)
            {
                case FinishMotion.Flip: animate = Flip; break;
                case FinishMotion.Slide: animate = Slide; break;
                default: yield break;
            }
            for (float t = 0; t < 1; t += Time.deltaTime / duration)
            {
                animate(t);
                yield return null;
            }
            animate(1);
        }

        private void Flip(float t)
        {
            float lift = 4 * t * (1 - t);
            _piece.localPosition = Vector3.up * (_surface + lift * 1.7f);
            _piece.localRotation = Quaternion.Euler(180 * t, 0, 0);
            Pose(new Vector3(-.6f,.35f,.32f) * lift, new Vector3(-30 * lift,0,0));
        }

        private void Slide(float t) =>
            _piece.localPosition = new Vector3(0, _surface, -2 * Mathf.SmoothStep(0,1,t));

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
            mark.localPosition = new Vector3(p.x, _surface, p.y);
            mark.localScale = new Vector3(radius, 1, radius);
            _marks.Add(mark);
        }
        public void MovePiece(Vector2 p) => _piece.localPosition = new Vector3(p.x, _surface, p.y);
        public void ResetPiece()
        {
            MovePiece(new Vector2(0, -2.35f));
            _piece.localScale = _pieceScale;
        }
        public void Shape(float ratio)
        {
            float width = Mathf.Clamp(.5f + ratio * .5f,.5f,1.45f);
            _piece.localScale = new Vector3(width, Mathf.Max(.25f, 1 - ratio * .65f), width);
        }
        public void Place(int index, bool more, bool success)
        {
            if (!success) _piece.gameObject.SetActive(false);
            _marks[index].gameObject.SetActive(false);
            _marks.RemoveAt(index);
            if (!more) return;
            _piece = Spawn(_source, Ingredients);
            ResetPiece();
        }
    }
}
