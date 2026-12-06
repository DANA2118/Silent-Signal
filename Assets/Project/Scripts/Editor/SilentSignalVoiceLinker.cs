using UnityEditor;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>Drop a voice recording into Assets/Project/Audio/VO (any sub-folder) named as its line's "file" in
    /// Resources/VoiceLines (e.g. VO_Ch01_02_MyBoat.mp3) and it is linked to that line automatically, and imported
    /// so the game can make it clear (decompressed on load, mono, high quality).
    /// Silent Signal > Audio > Link Voice Lines re-links everything by hand.</summary>
    public class SilentSignalVoiceLinker : AssetPostprocessor
    {
        const string VoiceFolder = "Assets/Project/Audio/VO";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(VoiceFolder)) return;
            var importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.9f;
            importer.defaultSampleSettings = s;
            importer.forceToMono = true;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
                if (path.StartsWith(VoiceFolder) && AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(AudioClip))
                {
                    EditorApplication.delayCall += LinkAll;
                    return;
                }
        }

        [MenuItem("Silent Signal/Audio/Link Voice Lines")]
        public static void LinkAll()
        {
            VoiceLines lines = Resources.Load<VoiceLines>("VoiceLines");
            if (lines == null) { Debug.LogWarning("No Resources/VoiceLines asset."); return; }
            int linked = 0, missing = 0;
            foreach (VoiceLines.Line line in lines.lines)
            {
                if (string.IsNullOrEmpty(line.file)) continue;
                AudioClip found = null;
                foreach (string guid in AssetDatabase.FindAssets(line.file + " t:AudioClip", new[] { VoiceFolder }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(p) == line.file) { found = AssetDatabase.LoadAssetAtPath<AudioClip>(p); break; }
                }
                if (found != null && line.clip != found) { line.clip = found; linked++; }
                if (line.clip == null) missing++;
            }
            if (linked > 0)
            {
                EditorUtility.SetDirty(lines);
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"Voice lines: {linked} newly linked, {lines.lines.Count - missing} of {lines.lines.Count} have a voice.");
        }
    }
}
