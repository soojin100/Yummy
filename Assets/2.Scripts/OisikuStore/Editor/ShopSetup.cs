using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RainbowBridge.ShopPlay
{
    public static class ShopSetup
    {
        static string folder;
        static Material Mat(string label, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null || shader == null)
                shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat,folder+"/"+label+".mat");
            return mat;
        }
        static GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, Transform parent=null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
        [MenuItem("Tools/Oisiku/Create Store Test")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets","OisikuDemo"));
            var oak = Mat("Oak",new Color(.54f,.31f,.17f));
            var white = Mat("Cream",new Color(.98f,.92f,.8f));
            var teal = Mat("Jade",new Color(.08f,.34f,.31f));
            var floor = Mat("Floor",new Color(.78f,.65f,.5f));
            Box("Floor",new Vector3(0,-.1f,0),new Vector3(12,.2f,10),floor);
            for(int side=-1;side<=1;side+=2)
            {
                Box("Wall",new Vector3(0,1.6f,side*5),new Vector3(12,3.2f,.15f),white);
                Box("Wall",new Vector3(side*6,1.6f,0),new Vector3(.15f,3.2f,10),white);
            }
            var player = new GameObject("Store Player");
            player.transform.position = new Vector3(0,.04f,-2.8f);
            var body = player.AddComponent<CharacterController>();
            body.height=1.8f; body.radius=.32f; body.center=Vector3.up*.9f;
            player.AddComponent<StoreBag>();
            var walker = player.AddComponent<ShopWalker>();
            var cam = Camera.main;
            if (!cam)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
            }
            walker.eye = cam;
            cam.transform.SetParent(player.transform,false);
            cam.transform.localPosition = new Vector3(0,1.6f,0);
            cam.transform.localRotation = Quaternion.identity;
            cam.nearClipPlane=.04f;
            cam.fieldOfView=70;
            var names = new [] {"백설기","딸기크림떡","아이스떡"};
            var colors = new [] {new Color(1,.85f,.55f),new Color(1,.52f,.59f),new Color(.42f,.77f,.97f)};
            Box("Supply table",new Vector3(0,.4f,-.75f),new Vector3(3.6f,.8f,.8f),oak);
            for(int i=0;i<3;i++)
            {
                var product = ScriptableObject.CreateInstance<StoreProduct>();
                product.title=names[i]; product.storage=(Keeping)i;
                product.tint=colors[i]; product.basePrice=10+i*5;
                AssetDatabase.CreateAsset(product,folder+"/Product"+i+".asset");
                var tint = Mat("Color"+i,colors[i]);
                var crate = Box(names[i],new Vector3((i-1)*1.15f,1,-.75f),
                    new Vector3(.95f,.4f,.6f),tint).AddComponent<StockCrate>();
                crate.stock = new Goods { product=product,grade=Quality.S,count=24 };
                crate.infiniteTestSupply=true;
                var root = new GameObject(StoreShelf.TypeName(product.storage)+" 진열대");
                root.transform.position = new Vector3((i-1)*2.35f,0,2.5f);
                var shelf = root.AddComponent<StoreShelf>();
                shelf.storage=product.storage;
                Box("Base",Vector3.up*.45f,new Vector3(2,.9f,1.1f),teal,root.transform);
                Box("Trim",Vector3.up*.86f,new Vector3(2.03f,.11f,1.13f),tint,root.transform);
                shelf.displayPieces = new Renderer[24];
                for (int j=0;j<24;j++)
                {
                    var part=Box("Piece "+(j+1),new Vector3((j%6-2.5f)*.31f,.99f,(j/6-1.5f)*.25f),
                        new Vector3(.26f,.15f,.21f),white,root.transform);
                    Object.DestroyImmediate(part.GetComponent<Collider>());
                    var renderer = part.GetComponent<Renderer>();
                    renderer.enabled=false;
                    shelf.displayPieces[j]=renderer;
                }
            }
            var counter = new GameObject("포장 계산대");
            counter.transform.position = new Vector3(4.2f,0,0);
            walker.till = counter.AddComponent<ShopTill>();
            Box("Counter",Vector3.up*.5f,new Vector3(1.3f,1,2),oak,counter.transform);
            Box("Register",Vector3.up*1.18f,new Vector3(.6f,.36f,.7f),teal,counter.transform);
            Selection.activeGameObject=player;
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene,folder+"/StoreTest.unity"))
                Debug.LogError("테스트 씬 저장 실패. 현재 씬을 직접 저장하세요.");
            else Debug.Log("테스트 씬 생성 완료. Play 후 앞의 상자를 바라보고 E를 누르세요.");
        }
    }
}
