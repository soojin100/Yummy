using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    public abstract class ShopTarget : MonoBehaviour
    {
        public abstract string Prompt(StoreBag bag);
        public abstract string Use(StoreBag bag);
        public virtual bool Repeat => false;
        public virtual string Take(StoreBag bag) => "수거할 수 없습니다";
    }
}
