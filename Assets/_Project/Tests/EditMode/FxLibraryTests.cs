using System.Linq;
using DeckArpg.Editor;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Guards the M5.6 FX atlas and library (docs/specs/m5.6-vfx-restyle.md). If these fail after a rebuild, re-run
    /// <c>python ArtSource/tools/build_fx_atlas.py</c>, then DeckArpg/Art/Build FX Library.
    /// </summary>
    public class FxLibraryTests
    {
        [TearDown]
        public void TearDown()
        {
            FxLibrary.Override = null;
            FxLibrary.ForceNone = false;
        }

        private static FxLibrary Committed()
        {
            var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>(FxLibraryBuilder.LibraryPath);
            Assert.IsNotNull(lib, "FX library missing: run DeckArpg/Art/Build FX Library");
            return lib;
        }

        [Test]
        public void Atlas_IsPointSampled_Clamped_Uncompressed_AndAtMost512()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(FxLibraryBuilder.AtlasPath);
            Assert.IsNotNull(importer, "atlas missing: run ArtSource/tools/build_fx_atlas.py");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, "neighbouring frames must not bleed");
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.AreEqual(512, importer.maxTextureSize);
            Assert.AreEqual(512, ArtImportRules.MaxTextureSizeFor(FxLibraryBuilder.AtlasPath));

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(FxLibraryBuilder.AtlasPath);
            Assert.AreEqual(512, tex.width, "the index's rects assume the full 512 px atlas");
            Assert.AreEqual(512, tex.height);
        }

        [Test]
        public void LineDash_IsPointSampled_Repeating_AndInTheLibrary()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(FxLibraryBuilder.LineDashPath);
            Assert.IsNotNull(importer, "line dash missing: run ArtSource/tools/build_fx_atlas.py");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureWrapMode.Repeat, importer.wrapMode, "the dash tiles along lines");
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(FxLibraryBuilder.LineDashPath);
            Assert.AreEqual(16, tex.width, "one dash (11 px + outline) and its gap");
            Assert.AreEqual(5, tex.height, "a 3 px ring band plus the 1 px outline each side");
            Assert.AreSame(tex, Committed().LineDash);
        }

        [Test]
        public void Library_HasEveryClip_WithFramesInsideTheAtlas()
        {
            var lib = Committed();
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(FxLibraryBuilder.AtlasPath), lib.Atlas);
            var atlasRect = new Rect(0, 0, lib.Atlas.width, lib.Atlas.height);
            foreach (var id in FxClipIds.All)
            {
                var clip = lib.Find(id);
                Assert.IsNotNull(clip, $"clip {id} missing");
                Assert.That(clip.FrameCount, Is.InRange(2, 8), id);
                Assert.Greater(clip.frameMs, 0, id);
                foreach (var r in clip.frames)
                {
                    Assert.AreEqual(clip.width, r.width, id);
                    Assert.AreEqual(clip.height, r.height, id);
                    Assert.IsTrue(atlasRect.Contains(r.min) && r.xMax <= atlasRect.xMax && r.yMax <= atlasRect.yMax,
                        $"{id} frame {r} is outside the atlas");
                }
                Assert.That(clip.pivot.x, Is.InRange(0f, 1f), id);
                Assert.That(clip.pivot.y, Is.InRange(0f, 1f), id);
            }
            Assert.AreEqual(FxClipIds.All.Length, lib.Clips.Select(c => c.id).Distinct().Count(),
                "the library holds exactly the clips the game names");
        }

        [Test]
        public void Library_IsLoadedFromResources()
        {
            Assert.AreEqual("Assets/_Project/Resources/FxLibrary.asset", FxLibraryBuilder.LibraryPath);
            Assert.IsNotNull(Resources.Load<FxLibrary>(FxLibrary.ResourcePath));
        }

        [Test]
        public void Frames_AreNotEmpty()
        {
            var lib = Committed();
            var path = AssetDatabase.GetAssetPath(lib.Atlas);
            var tex = new Texture2D(2, 2);
            Assert.IsTrue(tex.LoadImage(System.IO.File.ReadAllBytes(path)));
            try
            {
                foreach (var id in FxClipIds.All)
                {
                    var r = lib.Find(id).frames[lib.Find(id).FrameCount / 2];
                    var px = tex.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
                    Assert.IsTrue(px.Any(p => p.a > 0.5f), $"{id}'s middle frame is blank");
                }
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void Parse_ReadsTheIndex()
        {
            const string json = "{\"size\":512,\"clips\":[{\"id\":\"hit_spark\",\"source\":\"impacts/hit-spark\"," +
                                "\"loop\":false,\"frameMs\":90,\"width\":10,\"height\":12,\"pivotX\":0.5," +
                                "\"pivotY\":0.25,\"frames\":[{\"x\":0,\"y\":500,\"w\":10,\"h\":12}," +
                                "{\"x\":11,\"y\":500,\"w\":10,\"h\":12}]}]}";
            var clips = FxLibraryBuilder.Parse(json);
            Assert.AreEqual(1, clips.Count);
            var c = clips[0];
            Assert.AreEqual("hit_spark", c.id);
            Assert.AreEqual(2, c.FrameCount);
            Assert.AreEqual(new Rect(11, 500, 10, 12), c.frames[1]);
            Assert.AreEqual(new Vector2(0.5f, 0.25f), c.pivot);
            Assert.AreEqual(0.18f, c.Seconds, 1e-5f);
        }

        [Test]
        public void SpritesAndUvs_MapToTheClipsFrames()
        {
            var lib = ScriptableObject.CreateInstance<FxLibrary>();
            var atlas = new Texture2D(64, 32);
            try
            {
                lib.Atlas = atlas;
                lib.SetClips(new[]
                {
                    new FxClip
                    {
                        id = "a", frameMs = 100, width = 16, height = 8, pivot = new Vector2(0.5f, 0f),
                        frames = new[] { new Rect(0, 0, 16, 8), new Rect(32, 16, 16, 8) }
                    }
                });

                var sprites = lib.SpritesFor("a");
                Assert.AreEqual(2, sprites.Length);
                Assert.AreEqual(new Rect(32, 16, 16, 8), sprites[1].rect);
                Assert.AreSame(sprites, lib.SpritesFor("a"), "sprites are made once");
                Assert.AreEqual(new Vector4(0.25f, 0.25f, 0.5f, 0.5f), lib.UvFor(lib.Find("a"), 1));
                Assert.AreEqual(new Vector4(0.25f, 0.25f, 0.5f, 0.5f), lib.UvFor(lib.Find("a"), 9), "frame is clamped");
                Assert.IsEmpty(lib.SpritesFor("missing"));
                Assert.AreEqual(DsShaders.UnlitName, lib.Material.shader.name);
            }
            finally
            {
                foreach (var s in lib.SpritesFor("a")) Object.DestroyImmediate(s);
                Object.DestroyImmediate(lib.Material);
                Object.DestroyImmediate(lib);
                Object.DestroyImmediate(atlas);
            }
        }

        [Test]
        public void Active_HonoursTheTestSwitches()
        {
            var lib = ScriptableObject.CreateInstance<FxLibrary>();
            try
            {
                FxLibrary.Override = lib;
                Assert.AreSame(lib, FxLibrary.Active);
                FxLibrary.ForceNone = true;
                Assert.IsNull(FxLibrary.Active, "ForceNone = the pre-M5.6 look");
            }
            finally
            {
                Object.DestroyImmediate(lib);
            }
        }
    }
}
