using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes
{
    public sealed partial class BoxBarUI
    {
        static Sprite roundedSprite;
        static Sprite inventorySlotSprite;
        static Sprite keycapSprite;
        internal static Sprite RoundedSprite()
        {
            if(roundedSprite) return roundedSprite;
            var authored = Resources.Load<Sprite>("UI/RoundedPanel");
            if(authored) { roundedSprite = authored; return roundedSprite; }
            const int s=48, r=14;
            var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<s;y++) for(int x=0;x<s;x++)
            {
                float dx=Mathf.Max(r-x, x-(s-1-r), 0f);
                float dy=Mathf.Max(r-y, y-(s-1-r), 0f);
                float a = (dx==0f||dy==0f) ? 1f : Mathf.Clamp01(r-Mathf.Sqrt(dx*dx+dy*dy)+0.5f);
                tex.SetPixel(x,y,new Color(1f,1f,1f,a));
            }
            tex.Apply();
            roundedSprite=Sprite.Create(tex,new Rect(0,0,s,s),new Vector2(0.5f,0.5f),100f,0,SpriteMeshType.FullRect,new Vector4(r,r,r,r));
            return roundedSprite;
        }
        static Sprite InventorySlotSprite()
        {
            if(!inventorySlotSprite) inventorySlotSprite = Resources.Load<Sprite>("UI/InventorySlot");
            return inventorySlotSprite ? inventorySlotSprite : RoundedSprite();
        }
        static Sprite KeycapSprite()
        {
            if(keycapSprite) return keycapSprite;
            const int s=48, r=3;
            var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            for(int y=0;y<s;y++) for(int x=0;x<s;x++)
            {
                float dx=Mathf.Max(r-x, x-(s-1-r), 0f);
                float dy=Mathf.Max(r-y, y-(s-1-r), 0f);
                float a=(dx==0f||dy==0f)?1f:Mathf.Clamp01(r-Mathf.Sqrt(dx*dx+dy*dy)+0.5f);
                tex.SetPixel(x,y,new Color(0.04f,0.045f,0.05f,a));
            }
            tex.Apply();
            keycapSprite=Sprite.Create(tex,new Rect(0,0,s,s),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(r,r,r,r));
            return keycapSprite;
        }
        Image NewPanel(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite ? sprite : RoundedSprite();
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            // 드롭섀도로 떠 있는 종이 카드 느낌(깊이).
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.07f,0.09f,0.11f,0.34f);
            sh.effectDistance = new Vector2(0f,-5f);
            return img;
        }

        // 절차적 한지 패널 스프라이트: 섬유 질감 + 안쪽 음영 + 먹 남청 잉크 테두리, 9-slice.
        static Sprite hanjiSprite;
        static float Hash(float x,float y){ float v=Mathf.Sin(x*12.9898f+y*78.233f)*43758.5453f; return v-Mathf.Floor(v); }
        static Sprite HanjiPanel()
        {
            if(hanjiSprite) return hanjiSprite;
            hanjiSprite = Resources.Load<Sprite>("UI/hanji_panel"); // 구운 고품질 애셋 우선.
            if(hanjiSprite) return hanjiSprite;
            const int s=128; const float r=26f, bw=2.5f, half=s/2f;
            var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear};
            var baseC=new Color(0.984f,0.957f,0.890f);
            var ink=new Color(0.180f,0.275f,0.329f);
            for(int y=0;y<s;y++) for(int x=0;x<s;x++)
            {
                float px=x+0.5f-half, py=y+0.5f-half;
                float dx=Mathf.Abs(px)-(half-r), dy=Mathf.Abs(py)-(half-r);
                float ox=Mathf.Max(dx,0f), oy=Mathf.Max(dy,0f);
                float dist=Mathf.Sqrt(ox*ox+oy*oy)+Mathf.Min(Mathf.Max(dx,dy),0f)-r; // <0 안쪽
                float cov=Mathf.Clamp01(0.5f-dist);
                if(cov<=0f){ tex.SetPixel(x,y,new Color(0,0,0,0)); continue; }
                // 한지 섬유 질감: 미세 값 노이즈 + 가로 섬유결.
                float n=(Hash(x*0.37f,y*0.21f)-0.5f)*0.05f;
                float fiber=Mathf.Sin(y*0.6f+Hash(y*0.9f,3.1f)*6.2831f)*0.012f;
                float t=n+fiber;
                var col=new Color(baseC.r+t, baseC.g+t, baseC.b+t*0.8f);
                // 안쪽 가장자리 음영(깊이).
                float inner=Mathf.Clamp01((-dist-bw)/14f);
                float shade=Mathf.Lerp(0.88f,1f,inner);
                col=new Color(col.r*shade, col.g*shade, col.b*shade);
                // 먹 남청 잉크 테두리(바깥쪽으로 짙어짐).
                float border=Mathf.Clamp01((dist+bw*1.6f)/(bw*1.6f))*cov;
                col=Color.Lerp(col, ink, border*border*0.8f);
                tex.SetPixel(x,y,new Color(col.r,col.g,col.b, cov*0.9f));
            }
            tex.Apply();
            hanjiSprite=Sprite.Create(tex,new Rect(0,0,s,s),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(r,r,r,r));
            return hanjiSprite;
        }
        Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false; img.preserveAspect = true;
            if(!sprite) img.enabled = false;
            return img;
        }
        Text NewText(string name, RectTransform parent, Font f, Color color, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = f; t.fontSize = size; t.color = color; t.alignment = anchor;
            // Runtime order/focus labels must stay inside their authored card bounds.
            // The RectTransform supplies the containment width; never let a translated
            // label expand outside the panel.
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }
        // 절차적 마우스 아이콘(좌/우 버튼 강조). 절차 스프라이트라 런타임 전용·캐시.
        static readonly Sprite[] mouseSprites = new Sprite[2];
        static Sprite MouseSprite(bool right)
        {
            int idx = right?1:0;
            if(mouseSprites[idx]) return mouseSprites[idx];
            const int w=52,h=72;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var clear=new Color(0,0,0,0);
            var bodyC=new Color(0.12f,0.14f,0.17f,0.95f);
            var lineC=new Color(0.70f,0.74f,0.78f,1f);
            var accent=new Color(0.86f,0.72f,0.30f,1f);
            float cx=(w-1)/2f, cy=(h-1)/2f, rx=w/2f-1f, ry=h/2f-1f;
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                float nx=(x-cx)/rx, ny=(y-cy)/ry, d=nx*nx+ny*ny;
                if(d>1f){ tex.SetPixel(x,y,clear); continue; }
                Color col=bodyC;
                bool topHalf = y > cy+2f;
                if(topHalf && (right ? x>cx : x<cx)) col=accent;        // 눌리는 버튼 강조
                if(topHalf && Mathf.Abs(x-cx)<1.3f) col=lineC;          // 버튼 구분선
                if(Mathf.Abs(y-cy)<1.0f) col=lineC;                     // 허리선
                if(d>0.84f) col=lineC;                                  // 외곽선
                tex.SetPixel(x,y,col);
            }
            tex.Apply();
            mouseSprites[idx]=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(0.5f,0.5f),100f);
            return mouseSprites[idx];
        }
    }
}
