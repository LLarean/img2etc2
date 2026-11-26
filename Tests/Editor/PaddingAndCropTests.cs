using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using LLarean.IMG2ETC2;

namespace LLarean.IMG2ETC2.Tests
{
    // FIX_PLAN §1.2: resizing must not resample. Up pads a transparent border anchored at
    // the bottom left; Down crops the overflow. Original pixels stay byte-identical.
    public class PaddingAndCropTests
    {
        private string _testDir;
        private string _testDirAbs;

        [SetUp]
        public void SetUp()
        {
            _testDir = $"Assets/IMG2ETC2_PaddingTests_{Guid.NewGuid():N}";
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
        public void ResizeImages_Up_PadsTransparentBorderWithoutResampling()
        {
            var path = _testDirAbs + "/pad.png";
            var pattern = CreatePatternPng(path, 30, 30);
            AssetDatabase.Refresh();

            RunTool(RoundingMode.Up);

            var result = LoadPixels(path);
            Assert.AreEqual(32 * 32, result.Length, "30x30 must be padded to 32x32");

            // §2.6: the asset database must see the new size after the run,
            // not the stale resolution from before the reimport.
            var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(ToRel(path));
            Assert.AreEqual(32, imported.width, "imported texture width must be refreshed");
            Assert.AreEqual(32, imported.height, "imported texture height must be refreshed");

            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    var pixel = result[y * 32 + x];
                    if (x < 30 && y < 30)
                    {
                        var expected = pattern[y * 30 + x];
                        Assert.IsTrue(pixel.Equals(expected),
                            $"pixel ({x},{y}) was resampled: got {pixel}, expected {expected}");
                    }
                    else
                    {
                        Assert.AreEqual(0, pixel.a, $"border pixel ({x},{y}) must be transparent");
                    }
                }
            }
        }

        [Test]
        public void ResizeImages_Down_CropsBottomLeftRegionWithoutResampling()
        {
            var path = _testDirAbs + "/crop.png";
            var pattern = CreatePatternPng(path, 33, 33);
            AssetDatabase.Refresh();

            RunTool(RoundingMode.Down);

            var result = LoadPixels(path);
            Assert.AreEqual(32 * 32, result.Length, "33x33 must be cropped to 32x32");

            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    var expected = pattern[y * 33 + x];
                    var actual = result[y * 32 + x];
                    Assert.IsTrue(actual.Equals(expected),
                        $"pixel ({x},{y}) was resampled: got {actual}, expected {expected}");
                }
            }
        }

        [Test]
        public void ResizeImages_Down_SpriteBeyondNewBounds_LogsWarning()
        {
            var path = _testDirAbs + "/sheet.png";
            CreatePatternPng(path, 38, 38);
            AssetDatabase.Refresh();

            var importer = (TextureImporter)AssetImporter.GetAtPath(ToRel(path));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritesheet = new[]
            {
                new SpriteMetaData { name = "Near", rect = new Rect(0, 0, 16, 16) },
                new SpriteMetaData { name = "Far", rect = new Rect(24, 24, 16, 16) },
            };
            importer.SaveAndReimport();

            LogAssert.Expect(LogType.Warning, new Regex("extends beyond"));
            RunTool(RoundingMode.Down);
        }

        private void RunTool(RoundingMode mode)
        {
            AssetDatabase.Refresh();
            var models = new ImageLoader().LoadImages(_testDirAbs, false, mode);
            new ImageProcessor().ResizeImages(models, mode);
            AssetDatabase.Refresh();
        }

        private static Color32[] CreatePatternPng(string path, int width, int height)
        {
            var pattern = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pattern[y * width + x] = new Color32((byte)(x * 8), (byte)(y * 8), (byte)((x + y) * 4), 255);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pattern);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            return pattern;
        }

        private static Color32[] LoadPixels(string path)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));
            var pixels = texture.GetPixels32();
            UnityEngine.Object.DestroyImmediate(texture);
            return pixels;
        }

        private string ToRel(string absolutePath)
        {
            var dataPath = Application.dataPath.Replace('\\', '/');
            return "Assets" + absolutePath.Replace('\\', '/').Substring(dataPath.Length);
        }
    }
}
