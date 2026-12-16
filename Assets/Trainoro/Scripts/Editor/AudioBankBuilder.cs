using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// AUD-001 sounds (Codex, <c>ArtSource/Audio/export/</c> copied to <c>Assets/Trainoro/Art/Audio/</c>):
    /// import preset for phones, and Trainoro → Update Audio, which fills the game's <see cref="SoundBank"/> with the clips
    /// while keeping any mix tuning already made in the asset.
    /// </summary>
    public class AudioBankBuilder : AssetPostprocessor
    {
        public const string ClipFolder = "Assets/Trainoro/Art/Audio";
        /// <summary>Calm music (AUD-002, DR-029): stereo, streamed.</summary>
        public const string MusicFolder = ClipFolder + "/Music";
        public const string BankPath = "Assets/Trainoro/Resources/" + SoundBank.ResourcePath + ".asset";

        /// <summary>
        /// Mono everywhere (the game pans 2D voices itself). One-shots: decompressed on load, ADPCM (cheap to decode,
        /// ~3.5× smaller than PCM). The 60 s ambience loop: Vorbis, kept compressed in memory (~5.7 MB as PCM).
        /// </summary>
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ClipFolder + "/")) return;
            var ai = (AudioImporter)assetImporter;
            if (assetPath.StartsWith(MusicFolder + "/"))
            {
                // Music keeps its stereo image and is streamed from disk (a few MB per track would not fit in memory).
                ai.forceToMono = false;
                ai.loadInBackground = true;
                var m = ai.defaultSampleSettings;
                m.loadType = AudioClipLoadType.Streaming;
                m.compressionFormat = AudioCompressionFormat.Vorbis;
                m.quality = 0.5f;
                m.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                m.preloadAudioData = false;
                ai.defaultSampleSettings = m;
                return;
            }
            ai.forceToMono = true;
            ai.loadInBackground = false;
            var s = ai.defaultSampleSettings;
            bool loop = Path.GetFileNameWithoutExtension(assetPath).EndsWith("_loop"); // AUD-006: not hit_loop_01 (a loop stroke)
            s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = loop ? 0.45f : 1f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            ai.defaultSampleSettings = s;
        }

        [MenuItem("Trainoro/Update Audio (keeps mix tuning)")]
        public static void UpdateAudio()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            bool created = bank == null;
            if (created)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BankPath));
                bank = ScriptableObject.CreateInstance<SoundBank>();
                bank.entries = SoundBank.Defaults();
                AssetDatabase.CreateAsset(bank, BankPath);
            }

            // Every sound has an entry (new sounds get the defaults; existing tuning is kept).
            var defaults = SoundBank.Defaults();
            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
                if (bank.Get(id) == null) bank.entries.Add(defaults.Find(e => e.id == id));

            var clips = new List<AudioClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ClipFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(MusicFolder + "/")) continue; // music is filled below
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) clips.Add(clip);
            }
            clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var music = new List<AudioClip>();
            if (AssetDatabase.IsValidFolder(MusicFolder))
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { MusicFolder }))
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                    if (clip != null) music.Add(clip);
                }
            music.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            bank.music = music.ToArray();

            var report = new List<string>();
            var used = new HashSet<AudioClip>();
            foreach (var e in bank.entries)
            {
                var mine = clips.FindAll(c => SoundBank.Matches(e.id, c.name));
                e.clips = mine.ToArray();
                foreach (var c in mine) used.Add(c);
                report.Add($"{e.id}: {mine.Count}" + (mine.Count == 0 ? " (placeholder)" : ""));
            }
            foreach (var c in clips) if (!used.Contains(c)) report.Add($"unused file: {c.name}");

            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] Sound bank {(created ? "created" : "updated")} ({clips.Count} clips, {music.Count} music tracks): " + string.Join(", ", report));
        }
    }
}
