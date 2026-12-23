using UnityEngine;

namespace Oisiku.Boxes
{
    public sealed class CheckoutPiece : MonoBehaviour
    {
        internal CheckoutTray tray;
        internal int index;
        public void Pack(){ if(tray) tray.Pack(this); }
    }
}
