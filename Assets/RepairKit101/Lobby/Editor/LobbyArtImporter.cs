using UnityEditor;
using UnityEngine;

// Import settings for Lobby art: sprite, 48 PPU, point filter, no compression
public class LobbyArtImporter : AssetPostprocessor
{
    public const string ArtRoot = "Assets/RepairKit101/Lobby/Art";
    public const int PixelsPerUnit = 48;

    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').StartsWith(ArtRoot)) return;
        Apply((TextureImporter)assetImporter, assetPath);
    }

    public static bool Apply(TextureImporter ti, string path)
    {
        bool isProp = path.Replace('\\', '/').Contains("/Props/");
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        var before = new TextureImporterSettings();
        ti.ReadTextureSettings(before);

        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = PixelsPerUnit;
        s.filterMode = FilterMode.Point;
        s.mipmapEnabled = false;
        s.alphaIsTransparency = true;
        s.wrapMode = TextureWrapMode.Clamp;
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteExtrude = 0;
        s.spriteAlignment = isProp ? (int)SpriteAlignment.BottomCenter : (int)SpriteAlignment.Center;

        bool changed = before.textureType != s.textureType
                    || before.spriteMode != s.spriteMode
                    || !Mathf.Approximately(before.spritePixelsPerUnit, s.spritePixelsPerUnit)
                    || before.filterMode != s.filterMode
                    || before.mipmapEnabled != s.mipmapEnabled
                    || before.spriteAlignment != s.spriteAlignment
                    || before.spriteMeshType != s.spriteMeshType
                    || ti.textureCompression != TextureImporterCompression.Uncompressed;

        ti.SetTextureSettings(s);
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        // HUD icons are read at runtime to fix their colors
        if (path.Replace('\\', '/').Contains("/Resources/") && !ti.isReadable) { ti.isReadable = true; changed = true; }
        return changed;
    }
}
