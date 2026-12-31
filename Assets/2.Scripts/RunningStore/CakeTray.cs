using UnityEngine;

namespace Oisiku.Boxes
{
    // 수량은 CarryBox에서만 변경하고 쟁반은 해당 수량만 표시한다.
    internal sealed class CakeTray
    {
        readonly Renderer[] pieces;
        readonly StorePricing pricing;
        string painted;
        internal int Capacity => pieces.Length;
        internal Renderer this[int index] => pieces[index];

        internal CakeTray(CarryBox box, StorePricing prices, Material material, int capacity)
        {
            pricing = prices;
            pieces = new Renderer[capacity];
            int rows = Mathf.CeilToInt(Capacity / 6f);
            float depth = rows * .08f + .04f;
            var shape = box.GetComponent<BoxCollider>();
            shape.size = new Vector3(.52f, .07f, depth);
            shape.center = Vector3.up * .035f;
            if(box.transform.Find("Tray"))
            {
                for(int i=0;i<Capacity;i++)
                    pieces[i]=box.transform.Find("Cake "+(i+1)).GetComponent<Renderer>();
                Refresh(box);
                return;
            }
            var rim = new Color(.43f, .21f, .09f);
            GameObject Part(Vector3 pos, Vector3 size, Color tint) =>
                CheckoutTray.Block(box.transform, pos, size, material, tint);
            Part(Vector3.up * .01f, new Vector3(.52f, .02f, depth), new Color(.83f,.58f,.33f)).name = "Tray";
            foreach (int side in new[]{-1, 1})
            {
                Part(new Vector3(side*.253f,.03f,0), new Vector3(.014f,.025f,depth), rim);
                Part(new Vector3(0,.03f,side*(depth-.014f)/2), new Vector3(.492f,.025f,.014f), rim);
            }
            for (int i = 0; i < Capacity; i++)
            {
                var pos = new Vector3((i%6-2.5f)*.08f,.045f,(i/6-(rows-1)*.5f)*.08f);
                var cake = Part(pos, new Vector3(.074f,.05f,.074f), Color.white);
                cake.name = "Cake " + (i+1);
                pieces[i] = cake.GetComponent<Renderer>();
            }
            Refresh(box);
        }

        internal void Refresh(CarryBox box)
        {
            if (painted != box.itemId)
            {
                var recipe = pricing.Recipe(box.itemId);
                var tint = recipe?.Tint ?? Color.white;
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", tint);
                block.SetColor("_BaseColor", tint);
                foreach (var piece in pieces)
                {
                    if (recipe?.IsLayered == true && pricing.cooking) pricing.cooking.ApplyLayers(piece, recipe);
                    else piece.SetPropertyBlock(block);
                }
                painted = box.itemId;
            }
            for (int i = 0; i < Capacity; i++)
            {
                pieces[i].enabled = i < box.Quantity;
                if (!pieces[i].enabled) CakeFlight.Stop(pieces[i]);
            }
        }
    }
}
