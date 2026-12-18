// 추가: CookingScene 직접 조리 시험 전용 코드 (기존 매장 시스템과 분리).
using UnityEngine;
using UnityEngine.EventSystems;

namespace RainbowBridge.CookingExam
{
    public sealed class CookingInputController : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IDragHandler, IInitializePotentialDragHandler
    {
        private int? _pointer;
        private CookingMiniGameBase _game;
        private CookingStageView _view;
        public void Bind(CookingMiniGameBase game, CookingStageView view)
        {
            _pointer = null;
            _game = game;
            _view = view;
        }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer.HasValue || _game == null || _game.Done || e.button != PointerEventData.InputButton.Left) return;
            _pointer = e.pointerId;
            _game.Down(_view.Project(e.position), _view.Hit(e.position));
        }
        public void OnDrag(PointerEventData e)
        {
            if (_pointer == e.pointerId && !_game.Done) _game.Drag(_view.Project(e.position));
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (_pointer != e.pointerId) return;
            _pointer = null;
            if (!_game.Done) _game.Up(_view.Project(e.position));
        }
        private void OnApplicationFocus(bool focused)
        {
            if (focused || !_pointer.HasValue) return;
            _pointer = null;
            _game?.Cancel();
        }
    }
}
