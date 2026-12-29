using UnityEngine;

namespace Oisiku.Boxes
{
    public static class YummyVisuals
    {
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static void ApplyColor(Renderer renderer, Color color)
        {
            if (!renderer) return;
            Block.Clear();
            Block.SetColor("_BaseColor", color);
            Block.SetColor("_Color", color);
            renderer.SetPropertyBlock(Block);
        }

        public static void ApplyTexture(Renderer renderer, Texture texture)
        {
            if (!renderer || !texture) return;
            Block.Clear();
            Block.SetTexture("_BaseMap", texture);
            Block.SetTexture("_MainTex", texture);
            Block.SetColor("_BaseColor", Color.white);
            Block.SetColor("_Color", Color.white);
            renderer.SetPropertyBlock(Block);
        }
    }
}
