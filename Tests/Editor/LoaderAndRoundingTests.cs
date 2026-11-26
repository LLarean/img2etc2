using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using LLarean.IMG2ETC2;

namespace LLarean.IMG2ETC2.Tests
{
    // FIX_PLAN §2.7: extension matching is case-insensitive (.PNG/.JPG/.JPEG load).
    // FIX_PLAN §2.3: Down rounding a 1-3 px side must not produce a zero-size texture.
    public class LoaderAndRoundingTests
    {
        private string _testDir;
        private string _testDirAbs;

        [SetUp]
        public void SetUp()
        {
            _testDir = $"Assets/IMG2ETC2_LoaderTests_{NUnit.Framework.TestContext.CurrentContext.Test.Name}";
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
        public void LoadImages_UpperCaseExtensions_LoadsAllImages()
        {
            CreateJpg(_testDirAbs + "/SAMPLE.JPG", 30, 30);
            CreateJpg(_testDirAbs + "/Photo.Jpeg", 30, 30);
            CreatePng(_testDirAbs + "/Icon.PNG", 30, 30);
            File.WriteAllText(_testDirAbs + "/notes.txt", "not an image");
            AssetDatabase.Refresh();

            var models = new ImageLoader().LoadImages(_testDirAbs, false, RoundingMode.Up);

            Assert.AreEqual(3, models.Count, "all three images must load regardless of extension case");
            Assert.IsTrue(models.All(m => m.ResolutionStatus == ResolutionStatus.Wrong));
        }

        [Test]
        public void RoundToMultipleOfFour_DownOnTinySides_ClampsToFour()
        {
            Assert.AreEqual(4, ImageUtils.RoundToMultipleOfFour(1, RoundingMode.Down));
            Assert.AreEqual(4, ImageUtils.RoundToMultipleOfFour(3, RoundingMode.Down));
            Assert.AreEqual(4, ImageUtils.RoundToMultipleOfFour(4, RoundingMode.Down));
            Assert.AreEqual(8, ImageUtils.RoundToMultipleOfFour(9, RoundingMode.Down));
        }

        [Test]
        public void ResizeImages_TinyTextureDown_ConvertsToFourByFour()
        {
            CreateJpg(_testDirAbs + "/tiny.jpg", 3, 3);
            AssetDatabase.Refresh();

            var models = new ImageLoader().LoadImages(_testDirAbs, false, RoundingMode.Down);
            new ImageProcessor().ResizeImages(models, RoundingMode.Down);
            AssetDatabase.Refresh();

            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(_testDirAbs + "/tiny.png"));
            Assert.AreEqual(4, texture.width, "3x3 Down must become 4x4, not 0x0");
            Assert.AreEqual(4, texture.height);
            UnityEngine.Object.DestroyImmediate(texture);
        }

        [Test]
        public void ResizeImages_CorruptFile_ScanSkipsItAndBatchContinues()
        {
            var badPath = _testDirAbs + "/bad.png";
            var badBytes = new byte[] { 1, 2, 3, 4, 5 };
            File.WriteAllBytes(badPath, badBytes);
            CreateJpg(_testDirAbs + "/good.jpg", 30, 30);

            // AssetDatabase.Refresh logs an import error for the corrupt file;
            // our loader also warns when skipping it. Both are expected.
            LogAssert.Expect(LogType.Error, new Regex("Could not create asset"));
            LogAssert.Expect(LogType.Warning, new Regex("Skipped"));
            AssetDatabase.Refresh();

            var models = new ImageLoader().LoadImages(_testDirAbs, false, RoundingMode.Up);
            new ImageProcessor().ResizeImages(models, RoundingMode.Up);
            AssetDatabase.Refresh();

            Assert.AreEqual(1, models.Count, "corrupt file must be excluded from the batch");
            Assert.IsTrue(File.ReadAllBytes(badPath).SequenceEqual(badBytes),
                "corrupt file must stay byte-identical");
            Assert.IsTrue(File.Exists(_testDirAbs + "/good.png"), "good file must still be converted");
        }

        private static void CreateJpg(string path, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var bytes = texture.EncodeToJPG();
            UnityEngine.Object.DestroyImmediate(texture);
            File.WriteAllBytes(path, bytes);
        }

        private static void CreatePng(string path, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var bytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            File.WriteAllBytes(path, bytes);
        }
    }
}
