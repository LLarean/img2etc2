using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using LLarean.IMG2ETC2;

namespace LLarean.IMG2ETC2.Tests
{
    // FIX_PLAN §1.1: converting JPG → PNG must preserve the asset GUID, its importer
    // settings and every serialized reference (materials, prefab fields, sprite slices).
    public class GuidPreservationTests
    {
        private string _testDir;
        private string _testDirAbs;

        [SetUp]
        public void SetUp()
        {
            _testDir = $"Assets/IMG2ETC2_GuidTests_{Guid.NewGuid():N}";
            _testDirAbs = Path.GetFullPath(_testDir).Replace('\\', '/');
            Directory.CreateDirectory(_testDir);
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(_testDir);
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, true);
            if (File.Exists(_testDir + ".meta"))
                File.Delete(_testDir + ".meta");
            AssetDatabase.Refresh();
        }

        [Test]
        public void ResizeImages_JpgToPng_KeepsGuidAndSerializedReferences()
        {
            var name = $"photo_{Guid.NewGuid():N}";
            var jpgRel = $"{_testDir}/{name}.jpg";
            var pngRel = $"{_testDir}/{name}.png";
            CreateJpg(_testDirAbs + "/" + name + ".jpg", 30, 30);
            AssetDatabase.Refresh();

            var guidBefore = AssetDatabase.AssetPathToGUID(jpgRel);
            Assert.IsNotEmpty(guidBefore, "jpg must be imported before the run");

            var material = new Material(Shader.Find("Standard")) { mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(jpgRel) };
            var matRel = $"{_testDir}/{name}.mat";
            AssetDatabase.CreateAsset(material, matRel);

            RunTool();

            Assert.IsFalse(File.Exists(jpgRel), "source jpg must be replaced by png");
            Assert.IsTrue(File.Exists(pngRel), "png must be written");
            Assert.AreEqual(guidBefore, AssetDatabase.AssetPathToGUID(pngRel),
                "GUID must be preserved so serialized references keep working");

            var materialAfter = AssetDatabase.LoadAssetAtPath<Material>(matRel);
            var textureAfter = AssetDatabase.LoadAssetAtPath<Texture2D>(pngRel);
            Assert.IsTrue(materialAfter.mainTexture == textureAfter,
                "material reference must point at the converted texture");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConvertToPng_ImportOrDeletionFailure_RestoresOriginal(bool importFails)
        {
            var source = _testDirAbs + "/failed.jpg";
            var destination = _testDirAbs + "/failed.png";
            var sourceBytes = new byte[] { 1, 2, 3 };
            var metaBytes = new byte[] { 4, 5, 6 };
            File.WriteAllBytes(source, sourceBytes);
            File.WriteAllBytes(source + ".meta", metaBytes);

            Assert.Throws<IOException>(() => ImageProcessor.ConvertToPng(
                source, destination, new byte[] { 7, 8, 9 },
                path =>
                {
                    if (importFails)
                        throw new IOException("Import failed");
                },
                path =>
                {
                    Assert.IsFalse(importFails, "Deletion must follow import.");
                    File.Delete(source);
                    File.Delete(source + ".meta");
                    return false;
                }));

            CollectionAssert.AreEqual(sourceBytes, File.ReadAllBytes(source));
            CollectionAssert.AreEqual(metaBytes, File.ReadAllBytes(source + ".meta"));
            Assert.IsFalse(File.Exists(destination));
            Assert.IsFalse(File.Exists(destination + ".meta"));
            File.Delete(source);
            File.Delete(source + ".meta");
        }

        [Test]
        public void ConvertToPng_ExistingDestinationMeta_KeepsItAndTheSource()
        {
            var source = _testDirAbs + "/contested.jpg";
            var destination = _testDirAbs + "/contested.png";
            File.WriteAllBytes(source, new byte[] { 1 });
            File.WriteAllBytes(source + ".meta", new byte[] { 2 });
            File.WriteAllBytes(destination + ".meta", new byte[] { 3 });

            Assert.Throws<IOException>(() => ImageProcessor.ConvertToPng(
                source, destination, new byte[] { 4 }, path => Assert.Fail("Unexpected import"),
                path => throw new InvalidOperationException("Unexpected deletion")));

            CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(source));
            CollectionAssert.AreEqual(new byte[] { 2 }, File.ReadAllBytes(source + ".meta"));
            CollectionAssert.AreEqual(new byte[] { 3 }, File.ReadAllBytes(destination + ".meta"));
            Assert.IsFalse(File.Exists(destination));
            File.Delete(source);
            File.Delete(source + ".meta");
            File.Delete(destination + ".meta");
        }

        [Test]
        public void ResizeImages_JpgToPng_KeepsImporterSettings()
        {
            var name = $"icon_{Guid.NewGuid():N}";
            var jpgRel = $"{_testDir}/{name}.jpg";
            var pngRel = $"{_testDir}/{name}.png";
            CreateJpg(_testDirAbs + "/" + name + ".jpg", 30, 30);
            AssetDatabase.Refresh();

            var importer = (TextureImporter)AssetImporter.GetAtPath(jpgRel);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 123f;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();

            RunTool();

            var pngImporter = (TextureImporter)AssetImporter.GetAtPath(pngRel);
            Assert.IsNotNull(pngImporter, "converted png must be imported");
            Assert.AreEqual(TextureImporterType.Sprite, pngImporter.textureType);
            Assert.AreEqual(SpriteImportMode.Single, pngImporter.spriteImportMode);
            Assert.AreEqual(123f, pngImporter.spritePixelsPerUnit);
            Assert.AreEqual(FilterMode.Point, pngImporter.filterMode);
        }

        [Test]
        public void ResizeImages_JpgToPng_KeepsSpriteSubAssetReference()
        {
            var name = $"sheet_{Guid.NewGuid():N}";
            var jpgRel = $"{_testDir}/{name}.jpg";
            var pngRel = $"{_testDir}/{name}.png";
            CreateJpg(_testDirAbs + "/" + name + ".jpg", 32, 32);
            AssetDatabase.Refresh();

            var importer = (TextureImporter)AssetImporter.GetAtPath(jpgRel);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritesheet = new[] { new SpriteMetaData { name = "Slice", rect = new Rect(0, 0, 16, 16) } };
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAllAssetsAtPath(jpgRel).OfType<Sprite>().FirstOrDefault();
            Assert.IsNotNull(sprite, "sliced sprite must exist before the run");

            var holder = ScriptableObject.CreateInstance<SpriteReferenceHolder>();
            holder.sprite = sprite;
            var holderRel = $"{_testDir}/holder.asset";
            AssetDatabase.CreateAsset(holder, holderRel);

            RunTool();

            var holderAfter = AssetDatabase.LoadAssetAtPath<SpriteReferenceHolder>(holderRel);
            Assert.IsNotNull(holderAfter.sprite, "sprite reference must survive conversion");
            Assert.AreEqual("Slice", holderAfter.sprite.name, "sprite local id must be stable");
        }

        private void RunTool()
        {
            AssetDatabase.Refresh();
            var models = new ImageLoader().LoadImages(_testDirAbs, false, RoundingMode.Up);
            new ImageProcessor().ResizeImages(models, RoundingMode.Up);
            AssetDatabase.Refresh();
        }

        private static void CreateJpg(string path, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var bytes = texture.EncodeToJPG();
            UnityEngine.Object.DestroyImmediate(texture);
            File.WriteAllBytes(path, bytes);
        }
    }

    public class SpriteReferenceHolder : ScriptableObject
    {
        public Sprite sprite;
    }
}
