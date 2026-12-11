using UnityEditor;
using UnityEngine;

// Long music tracks stream from disk instead of being decompressed into memory.
public class MusicImportSettings : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Audio/Music/")) return;
        var importer = (AudioImporter)assetImporter;
        var s = importer.defaultSampleSettings;
        s.loadType = AudioClipLoadType.Streaming;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.6f;
        importer.defaultSampleSettings = s;
    }
}
