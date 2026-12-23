using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Oisiku.Boxes
{
    public static class BoxDemoBuilder
    {
        static Transform Node(string name,Transform parent,Vector3 pos)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=pos;
            return t;
        }
        static GameObject Block(Transform parent,Vector3 pos,Vector3 size,Material mat,bool solid=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;
            go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=mat;
            if(!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        static string path;
        static Material Paint(string name,Color color)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader || !UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline)
                shader=Shader.Find("Standard");
            var m=new Material(shader){color=color};
            AssetDatabase.CreateAsset(m,path+"/"+name+".mat");
            return m;
        }

        [MenuItem("Tools/Oisiku/Create Display Demo")]
        static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode ||
               !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            const string source="Assets/DisplayDemo/DisplayDemo.unity";
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(source))
            {
                var copy=AssetDatabase.GenerateUniqueAssetPath(source);
                if(AssetDatabase.CopyAsset(source,copy)) EditorSceneManager.OpenScene(copy);
                else Debug.LogError("데모 씬 복사 실패");
                return;
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            path=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets","DisplayDemo"));
            var cream=Paint("Cream",new Color(.96f,.87f,.69f));
            var oak=Paint("Oak",new Color(.49f,.29f,.15f));
            var green=Paint("Green",new Color(.12f,.39f,.31f));
            var pink=Paint("Pink",new Color(.89f,.45f,.51f));
            var blue=Paint("Blue",new Color(.32f,.6f,.84f));
            Block(null,new Vector3(0,-.1f,0),new Vector3(12,.2f,10),cream);
            foreach(int sign in new[]{-1,1})
            {
                Block(null,new Vector3(sign*6,1.6f,0),new Vector3(.2f,3.2f,10),oak);
                Block(null,new Vector3(0,1.6f,sign*5),new Vector3(12,3.2f,.2f),oak);
            }
            var player=Node("Player",null,new Vector3(-.6f,.03f,-1.9f)).gameObject;
            var body=player.AddComponent<CharacterController>();
            body.center=Vector3.up*.9f; body.height=1.8f; body.radius=.3f;
            var cam=Camera.main;
            if(!cam) { cam=new GameObject("Main Camera").AddComponent<Camera>(); cam.tag="MainCamera"; }
            cam.transform.SetParent(player.transform,false);
            cam.transform.localPosition=Vector3.up*1.58f;
            cam.transform.localRotation=Quaternion.Euler(15,0,0);
            cam.nearClipPlane=.03f; cam.fieldOfView=68;
            var hand=Node("HandPoint",cam.transform,new Vector3(.14f,-.30f,.77f));
            hand.localRotation=Quaternion.Euler(-9,0,0);
            player.AddComponent<FiveBoxInventory>().handPoint=hand;
            player.AddComponent<BoxInput>().view=cam;
            player.AddComponent<BoxBarUI>();
            player.AddComponent<DemoWalk>().view=cam;
            string[] names={"백설기","백설기","쑥설기","딸기설기","아이스떡","백설기"};
            string[] ids={"white","white","mugwort","berry","ice","white"};
            var grades=new[]{BoxGrade.S,BoxGrade.S,BoxGrade.B,BoxGrade.A,BoxGrade.C,BoxGrade.F};
            var mats=new[]{cream,cream,green,pink,blue,cream};
            for(int i=0;i<6;i++)
            {
                var root=Node("Stand "+(i+1),null,new Vector3((i-2.5f)*1.2f,0,0));
                var stand=root.gameObject.AddComponent<BoxStand>();
                Block(root,new Vector3(0,.42f,0),new Vector3(1.12f,.84f,.83f),green);
                Block(root,new Vector3(0,.88f,0),new Vector3(1.15f,.08f,.86f),oak);
                stand.anchor=Node("Anchor",root,new Vector3(0,1.02f,0));
                var t=Node(names[i],stand.anchor,Vector3.zero);
                var box=t.gameObject.AddComponent<CarryBox>();
                t.GetComponent<BoxCollider>().size=new Vector3(.49f,.2f,.34f);
                Block(t,Vector3.down*.025f,new Vector3(.49f,.15f,.34f),oak,false);
                Block(t,Vector3.up*.074f,new Vector3(.47f,.05f,.32f),mats[i],false);
                Block(t,Vector3.up*.105f,new Vector3(.055f,.013f,.33f),i==5?pink:cream,false);
                box.SetContents(ids[i],names[i],BoxKind.Food,i==4?BoxStorage.Frozen:
                    i==3?BoxStorage.Refrigerated:BoxStorage.Normal,grades[i],i==1?12:24);
                var so=new SerializedObject(stand);
                so.FindProperty("initialBox").objectReferenceValue=box;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var shelves=Node("Shelves",null,Vector3.zero);
            for(int i=0;i<5;i++)
            {
                var t=Node("Display "+(i+1),shelves,new Vector3(-4+i*1.5f,0,4));
                var slot=t.gameObject.AddComponent<DisplaySlot>();
                slot.storage=i<3?BoxStorage.Normal:i==3?BoxStorage.Refrigerated:BoxStorage.Frozen;
                var hit=t.GetComponent<BoxCollider>();
                hit.center=Vector3.up*.55f;hit.size=new Vector3(1.43f,1.1f,1.12f);
                Block(t,Vector3.up*.44f,new Vector3(1.43f,.88f,1.1f),oak,false);
                Block(t,Vector3.up*.91f,new Vector3(1.44f,.08f,1.12f),i<3?cream:i==3?pink:blue,false);
                slot.visitPoint=Node("Visit",t,new Vector3(0,0,-1.1f));
                slot.pieces=new Renderer[24];
                for(int j=0;j<24;j++)
                {
                    var r=Block(t,new Vector3((j%6-2.5f)*.223f,1,(j/6-1.5f)*.25f),
                        new Vector3(.195f,.1f,.21f),cream,false).GetComponent<Renderer>();
                    r.enabled=false;slot.pieces[j]=r;
                }
            }
            var bin=Block(null,new Vector3(4.5f,.5f,0),new Vector3(.8f,1,.8f),pink).AddComponent<WasteBin>();
            bin.name="상자 폐기함";
            var desk=Node("포장 계산대",null,new Vector3(3.8f,0,2.1f));
            var till=desk.gameObject.AddComponent<TakeoutCounter>();
            till.day=desk.gameObject.AddComponent<DayManager>();
            till.customers=desk.gameObject.AddComponent<CustomerManager>();
            till.navigation=desk.gameObject.AddComponent<StoreNavigation>();
            till.interval=30;
            till.pricing=desk.gameObject.AddComponent<StorePricing>();
            var tablet=desk.gameObject.AddComponent<PriceTablet>();
            tablet.layout=desk.gameObject.AddComponent<ShopLayout>();
            tablet.layout.desk=till;
            tablet.staff=desk.gameObject.AddComponent<ShopStaff>();
            tablet.staff.desk=till;
            tablet.counter=till;
            tablet.player=player.GetComponent<BoxInput>();
            var phone=desk.gameObject.AddComponent<SupplyPhone>();
            phone.counter=till;phone.carton=oak;
            phone.dropPoint=Node("DeliveryPoint",null,new Vector3(-4,0,-2));
            Block(null,new Vector3(-4,.004f,-2),new Vector3(1,.008f,.9f),blue,false);
            player.AddComponent<DemoRestock>().day=till.day;
            till.waste=bin;till.shelfRoot=shelves;
            Block(desk,Vector3.up*.46f,new Vector3(1.2f,.92f,1.55f),green);
            Block(desk,Vector3.up*1.07f,new Vector3(.6f,.3f,.7f),oak);
            till.entrance=Node("Entry",null,new Vector3(-5.4f,0,1.4f));
            till.exit=Node("Exit",null,new Vector3(-5.4f,0,.85f));
            till.first=Node("Line",null,new Vector3(2.6f,0,2.1f));
            till.first.rotation=Quaternion.Euler(0,90,0);
            var guest=Node("Guest template",null,Vector3.zero);
            Block(guest,Vector3.up*.77f,new Vector3(.48f,.73f,.34f),blue,false);
            Block(guest,Vector3.up*1.39f,new Vector3(.49f,.48f,.45f),cream,false);
            foreach(int side in new[]{-1,1})
            {
                Block(guest,new Vector3(side*.12f,.22f,0),new Vector3(.18f,.44f,.22f),oak,false);
                Block(guest,new Vector3(side*.1f,1.41f,.23f),new Vector3(.05f,.065f,.03f),oak,false);
            }
            guest.gameObject.SetActive(false);
            till.customerModel=guest;
            Selection.activeGameObject=player;
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,path+"/DisplayDemo.unity")) Debug.LogError("씬 저장 실패");
        }
    }
}
