using UnityEngine;
namespace Oisiku.Boxes.Legacy
{
    [RequireComponent(typeof(FiveBoxInventory))]
    public sealed class BoxBarUI : MonoBehaviour
    {
        public Font font;
        GUIStyle label;
        FiveBoxInventory bag;
        BoxInput input;
        void Awake()
        {
            bag=GetComponent<FiveBoxInventory>();
            input=GetComponent<BoxInput>();
            if(!font) font=Font.CreateDynamicFontFromOSFont(
                new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},16);
        }
        void Fill(Rect rect,Color c)
        {
            GUI.color=c;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void OnGUI()
        {
            if(!bag || (input && input.blocked)) return;
            if(label==null)
            {
                label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=16};
                label.normal.textColor=Color.white;
                if(font) label.font=font;
            }
            var matrix=GUI.matrix;
            var color=GUI.color;
            float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/910f,Screen.height/500f));
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float x=Screen.width/(2*scale),y=Screen.height/scale;
            if(input && input.enabled)
            {
                GUI.Label(new Rect(x-12,y/2-12,24,24),"+",label);
                string hint=string.IsNullOrEmpty(input.Message)?input.Prompt:input.Message;
                if(!string.IsNullOrEmpty(hint))
                {
                    var r=new Rect(x-365,y-121,730,34);
                    Fill(r,new Color(.08f,.09f,.11f,.85f));
                    GUI.Label(r,hint,label);
                }
            }
            for(int i=0;i<FiveBoxInventory.Capacity;i++)
            {
                var box=bag.At(i);
                var r=new Rect(x-432+i*174,y-78,168,62);
                bool selected=bag.Selected==i;
                Fill(r,selected?new Color(.08f,.35f,.28f,.98f):new Color(.10f,.10f,.12f,.88f));
                if(selected) Fill(new Rect(r.x,r.y,r.width,3),new Color(1,.8f,.46f));
                GUI.Label(r,(i+1)+(selected?"  선택":"")+"\n"+(box?box.Label:"빈칸"),label);
            }
            GUI.color=color;
            GUI.matrix=matrix;
        }
    }
}
