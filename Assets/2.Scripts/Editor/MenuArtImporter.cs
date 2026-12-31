using UnityEditor;
using UnityEngine;

namespace RainbowBridge.EditorTools
{
    // Resources/MenuArt 아래 PNG를 UI용 Sprite로 자동 임포트한다(3D 프로젝트 기본은 Default 타입이라 필요).
    public sealed class MenuArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var p = assetPath.Replace("\\", "/");
            if (!p.Contains("Resources/MenuArt/")) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
        }

        [MenuItem("Tools/Yummy/Reimport Menu Art")]
        static void Reimport()
        {
            AssetDatabase.ImportAsset("Assets/Resources/MenuArt", ImportAssetOptions.ImportRecursive);
            Debug.Log("[MenuArt] Resources/MenuArt 스프라이트 재임포트 완료.");
        }
    }
}
