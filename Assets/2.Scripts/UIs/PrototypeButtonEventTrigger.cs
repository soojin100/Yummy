using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RainbowBridge
{
    [RequireComponent(typeof(EventTrigger))]
    public sealed class PrototypeButtonEventTrigger : MonoBehaviour
    {
        private Action _onClick;

        public void Bind(Action onClick)
        {
            _onClick = onClick;
            var trigger = GetComponent<EventTrigger>();
            trigger.triggers.Clear();

            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => _onClick?.Invoke());
            trigger.triggers.Add(entry);
        }
    }
}
