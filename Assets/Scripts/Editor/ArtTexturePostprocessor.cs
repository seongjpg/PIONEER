// 역할: Assets/Art/Objects와 Assets/Art/UI/Icons 아래 PNG에 명세 2.1의 가져오기 설정을 자동으로 적용한다.
// 의존: UnityEditor.AssetPostprocessor, TextureImporter
// 비고: 가져올 때마다 적용하므로 Inspector에서 바꾼 값은 Reimport 때 되돌아간다. 값을 바꾸려면 이 파일의 상수를 고친다.
//       Objects는 맵 위에서 줌으로 작아지므로 Mip Maps를 켜고, UI 전용인 Icons는 끈다.
using UnityEditor;

public class ArtTexturePostprocessor : AssetPostprocessor
{
    private const string ObjectsFolder = "Assets/Art/Objects/";
    private const string IconsFolder = "Assets/Art/UI/Icons/";
    private const int MaxSize = 512;
    private const string AndroidPlatform = "Android";

    // 품질이 부족하면 ASTC_4x4로 바꾼다 (명세 2.1)
    private const TextureImporterFormat AndroidFormat = TextureImporterFormat.ASTC_6x6;

    // 대상 폴더의 PNG면 텍스처 가져오기 설정을 덮어쓴다
    private void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) return;

        bool isObject = path.StartsWith(ObjectsFolder, System.StringComparison.OrdinalIgnoreCase);
        bool isIcon = path.StartsWith(IconsFolder, System.StringComparison.OrdinalIgnoreCase);
        if (!isObject && !isIcon) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = isObject;
        importer.maxTextureSize = MaxSize;

        TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings(AndroidPlatform);
        android.overridden = true;
        android.maxTextureSize = MaxSize;
        android.format = AndroidFormat;
        importer.SetPlatformTextureSettings(android);
    }
}
