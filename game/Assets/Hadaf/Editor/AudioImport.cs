using UnityEditor;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// Import settings for the match audio staged into HadafLocal/Audio: kept compressed in memory (Vorbis),
    /// decoded as it plays, so the ~4 minutes of crowd loops cost a few MB instead of ~45 MB of PCM.
    public sealed class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("HadafLocal/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            s.preloadAudioData = true;
            imp.defaultSampleSettings = s;
            imp.forceToMono = false;
            imp.loadInBackground = false;
        }
    }
}
