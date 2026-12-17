using UnityEngine;
using UnityEngine.EventSystems;

public sealed class BattleFieldInput : MonoBehaviour, IPointerClickHandler
{
    public BattleUIManager Owner { get; set; }

    public void OnPointerClick(PointerEventData data)
    {
        if (Owner && data.button == PointerEventData.InputButton.Left)
            Owner.Pick(data.position);
    }
}
