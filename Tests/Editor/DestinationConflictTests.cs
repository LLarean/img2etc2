using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using LLarean.IMG2ETC2;

namespace LLarean.IMG2ETC2.Tests
{
    // FIX_PLAN §1.5: a JPG/JPEG source must never destroy an existing file at its
    // PNG destination. Conflicting operations are skipped, sources stay byte-identical.
    public class DestinationConflictTests
    {
        private string _testDir;

        [SetUp]
        public void SetUp()
        {
            _testDir = $"Assets/IMG2ETC2_ConflictTests_{Guid.NewGuid():N}";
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
        public void ResizeImages_ExistingPngAtDestination_BothFilesStayByteIdentical()
        {
            var jpgPath = _testDir + "/sample.jpg";
            var pngPath = _testDir + "/sample.png";

            var jpgBytes = CreateJpg(jpgPath, 30, 30);
            var pngBytes = CreatePng(pngPath, 32, 32);

            RunTool();

            Assert.IsTrue(File.Exists(jpgPath), "conflicting source must be kept");
            Assert.IsTrue(File.ReadAllBytes(jpgPath).SequenceEqual(jpgBytes),
                "conflicting source must stay byte-identical");
            Assert.IsTrue(File.ReadAllBytes(pngPath).SequenceEqual(pngBytes),
                "existing png must stay byte-identical");
        }

        [Test]
        public void ResizeImages_JpgAndJpegClaimSamePng_BothSkipped()
        {
            var jpgPath = _testDir + "/sample.jpg";
            var jpegPath = _testDir + "/sample.jpeg";
            var pngPath = _testDir + "/sample.png";

            var jpgBytes = CreateJpg(jpgPath, 30, 30);
            var jpegBytes = CreateJpg(jpegPath, 34, 34);

            RunTool();

            Assert.IsTrue(File.ReadAllBytes(jpgPath).SequenceEqual(jpgBytes), "sample.jpg must be kept");
            Assert.IsTrue(File.ReadAllBytes(jpegPath).SequenceEqual(jpegBytes), "sample.jpeg must be kept");
            Assert.IsFalse(File.Exists(pngPath), "contested png must not be created");
        }

        [Test]
        public void ResizeImages_NoConflict_JpgConvertedToPng()
        {
            var jpgPath = _testDir + "/photo.jpg";
            var pngPath = _testDir + "/photo.png";

            CreateJpg(jpgPath, 30, 30);

            RunTool();

            Assert.IsFalse(File.Exists(jpgPath), "source jpg must be replaced by png");
            Assert.IsTrue(File.Exists(pngPath), "png must be written");
        }

        private void RunTool()
        {
            AssetDatabase.Refresh();
            var models = new ImageLoader().LoadImages(_testDir, false, RoundingMode.Up);
            new ImageProcessor().ResizeImages(models, RoundingMode.Up);
            AssetDatabase.Refresh();
        }

        private static byte[] CreateJpg(string path, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var bytes = texture.EncodeToJPG();
            UnityEngine.Object.DestroyImmediate(texture);
            File.WriteAllBytes(path, bytes);
            return bytes;
        }

        private static byte[] CreatePng(string path, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(Enumerable.Repeat(new Color32(10, 200, 30, 255), width * height).ToArray());
            texture.Apply();
            var bytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            File.WriteAllBytes(path, bytes);
            return bytes;
        }
    }
}
