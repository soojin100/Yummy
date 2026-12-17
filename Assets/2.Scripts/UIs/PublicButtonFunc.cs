using UnityEngine;
using UnityEngine.EventSystems;

namespace RainbowBridge
{
    [RequireComponent(typeof(EventTrigger))]
    public sealed class PublicButtonFunc : MonoBehaviour
    {
        [SerializeField] private UIName openWindow;

        private void Awake()
        {
            var trigger = GetComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => UIManager.Instance?.Open(openWindow));
            trigger.triggers.Add(entry);
        }
    }
}
