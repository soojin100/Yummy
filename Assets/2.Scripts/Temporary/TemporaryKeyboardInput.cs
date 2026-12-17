using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(TemporaryMover))]
public sealed class TemporaryKeyboardInput : MonoBehaviour
{
    private TemporaryMover _mover;

    private void Awake() => _mover = GetComponent<TemporaryMover>();

    private void Update()
    {
        var keys = Keyboard.current;
        Vector2 input = Vector2.zero;
        if (keys != null)
        {
            if (keys.wKey.isPressed || keys.upArrowKey.isPressed) input.y++;
            if (keys.sKey.isPressed || keys.downArrowKey.isPressed) input.y--;
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) input.x--;
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) input.x++;
        }
        _mover.SetInput(input);
    }

    private void OnDisable() => _mover.SetInput(Vector2.zero);
}
