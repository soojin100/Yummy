#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
#if UNITY_EDITOR
        internal bool TestBlocked(Vector3 at)
        {
            target=RootAt(at);picked=true;RefreshRoutes();
            return !routesOK && alerts.Count>0;
        }
        internal void TestInstall(Vector3 at)
        {
            target=RootAt(at);picked=true;
            RefreshRoutes();
            if(!routesOK) throw new System.Exception(routeHint);
            ShowOriginal(true);
            Physics.SyncTransforms();
            Install(carrier);
            if(carrier){ShowOriginal(false);throw new System.Exception(message);}
        }
        internal void TestCancel()=>TogglePlacement();
        internal void TestReturn()=>EndCarry();
#endif
    }
}
