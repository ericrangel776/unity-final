using System;
using System.Collections.Generic;
using DeckArpg.Gameplay;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Fills <see cref="FxLibrary"/> (<see cref="LibraryPath"/>, under Resources) from the atlas index that
    /// <c>ArtSource/tools/build_fx_atlas.py</c> writes next to the atlas (docs/specs/m5.6-vfx-restyle.md).
    /// </summary>
    public static class FxLibraryBuilder
    {
        public const string AtlasPath = ArtImportRules.FxTextureRoot + "fx_atlas.png";
        public const string IndexPath = ArtImportRules.FxTextureRoot + "fx_atlas.json";
        public const string LineDashPath = ArtImportRules.FxTextureRoot + ArtImportRules.FxLineDashFile;
        public const string LibraryPath = "Assets/_Project/Resources/" + FxLibrary.ResourcePath + ".asset";

        [Serializable] private sealed class IndexFrame { public int x, y, w, h; }

        [Serializable]
        private sealed class IndexClip
        {
            public string id, source;
            public bool loop;
            public int frameMs, width, height;
            public float pivotX, pivotY;
            public IndexFrame[] frames;
        }

        [Serializable] private sealed class Index { public int size; public IndexClip[] clips; }

        [MenuItem("DeckArpg/Art/Build FX Library")]
        public static void BuildMenu()
        {
            var lib = Build();
            Debug.Log(lib != null ? $"FX library: {lib.Clips.Count} clips -> {LibraryPath}" : "FX library not built (see errors).");
        }

        /// <summary>Creates or refreshes the library asset. Returns null if the atlas or its index is missing.</summary>
        public static FxLibrary Build()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(IndexPath);
            if (atlas == null || json == null)
            {
                Debug.LogError($"Missing {AtlasPath} or {IndexPath}: run ArtSource/tools/build_fx_atlas.py first.");
                return null;
            }

            var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
            if (lib == null)
            {
                StarterContentBuilder.EnsureFolder(LibraryPath.Substring(0, LibraryPath.LastIndexOf('/')));
                lib = ScriptableObject.CreateInstance<FxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            lib.Atlas = atlas;
            lib.LineDash = AssetDatabase.LoadAssetAtPath<Texture2D>(LineDashPath); // optional: lines stay plain without it
            lib.SetClips(Parse(json.text));
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        /// <summary>The clips in an atlas index (fx_atlas.json).</summary>
        public static List<FxClip> Parse(string json)
        {
            var index = JsonUtility.FromJson<Index>(json);
            var clips = new List<FxClip>();
            if (index?.clips == null) return clips;
            foreach (var c in index.clips)
            {
                var frames = new Rect[c.frames?.Length ?? 0];
                for (int i = 0; i < frames.Length; i++)
                    frames[i] = new Rect(c.frames[i].x, c.frames[i].y, c.frames[i].w, c.frames[i].h);
                clips.Add(new FxClip
                {
                    id = c.id,
                    source = c.source,
                    loop = c.loop,
                    frameMs = c.frameMs,
                    width = c.width,
                    height = c.height,
                    pivot = new Vector2(c.pivotX, c.pivotY),
                    frames = frames
                });
            }
            return clips;
        }
    }
}
