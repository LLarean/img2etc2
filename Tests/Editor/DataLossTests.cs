using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using LLarean.IMG2ETC2;

namespace LLarean.IMG2ETC2.Tests
{
    // FIX_PLAN §2.8: the pipeline must not silently destroy data. 16-bit PNGs are
    // skipped with a warning (decode would downsample to 8-bit); files with an
    // embedded ICC color profile are warned about but proceed.
    public class DataLossTests
    {
        private string _testDir;
        private string _testDirAbs;

        [SetUp]
        public void SetUp()
        {
            _testDir = $"Assets/IMG2ETC2_DataLossTests_{TestContext.CurrentContext.Test.Name}";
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
        public void ResizeImages_16BitPng_SkipsFileAndKeepsBytes()
        {
            var path = _testDirAbs + "/deep.png";
            var bytes = Build16BitPng(5, 5);
            File.WriteAllBytes(path, bytes);
            AssetDatabase.Refresh();

            LogAssert.Expect(LogType.Warning, new Regex("16-bit PNG"));

            var models = new ImageLoader().LoadImages(_testDirAbs, false, RoundingMode.Up);
            Assert.AreEqual(1, models.Count, "16-bit png must still load for scanning");
            new ImageProcessor().ResizeImages(models, RoundingMode.Up);
            AssetDatabase.Refresh();

            Assert.IsTrue(File.ReadAllBytes(path).SequenceEqual(bytes),
                "16-bit png must stay byte-identical");
        }

        [Test]
        public void HasEmbeddedColorProfile_JpegWithIccMarker_True()
        {
            var bytes = new byte[100];
            bytes[0] = 0xFF; bytes[1] = 0xD8; bytes[2] = 0xFF; // JPEG SOI + next marker
            var marker = Encoding.ASCII.GetBytes("ICC_PROFILE");
            Array.Copy(marker, 0, bytes, 10, marker.Length);
            var path = _testDirAbs + "/profiled.jpg";
            File.WriteAllBytes(path, bytes);

            Assert.IsTrue(ImageUtils.HasEmbeddedColorProfile(path));
        }

        [Test]
        public void HasEmbeddedColorProfile_PlainJpeg_False()
        {
            var bytes = new byte[100];
            bytes[0] = 0xFF; bytes[1] = 0xD8; bytes[2] = 0xFF;
            var path = _testDirAbs + "/plain.jpg";
            File.WriteAllBytes(path, bytes);

            Assert.IsFalse(ImageUtils.HasEmbeddedColorProfile(path));
        }

        [Test]
        public void HasEmbeddedColorProfile_PngWithIccChunk_True()
        {
            using var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            WriteRawChunk(png, "IHDR", new byte[13]);
            WriteRawChunk(png, "iCCP", Encoding.ASCII.GetBytes("profile\0\0raw-bytes"));
            WriteRawChunk(png, "IEND", Array.Empty<byte>());
            var path = _testDirAbs + "/profiled.png";
            File.WriteAllBytes(path, png.ToArray());

            Assert.IsTrue(ImageUtils.HasEmbeddedColorProfile(path));
        }

        [Test]
        public void HasEmbeddedColorProfile_PngWithoutIccChunk_False()
        {
            using var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            WriteRawChunk(png, "IHDR", new byte[13]);
            WriteRawChunk(png, "IDAT", new byte[4]);
            WriteRawChunk(png, "IEND", Array.Empty<byte>());
            var path = _testDirAbs + "/plain.png";
            File.WriteAllBytes(path, png.ToArray());

            Assert.IsFalse(ImageUtils.HasEmbeddedColorProfile(path));
        }

        // A minimal but valid 5x5 (or wxh) 16-bit RGB PNG. Unity imports it fine,
        // but our pipeline must refuse to downsample it to 8-bit.
        private static byte[] Build16BitPng(int width, int height)
        {
            var raw = new byte[height * (1 + width * 3 * 2)]; // filter byte 0 + RGB16 pixels, all zeros

            using var zlib = new MemoryStream();
            zlib.WriteByte(0x78); // zlib header
            zlib.WriteByte(0x01);
            using (var deflate = new DeflateStream(zlib, CompressionMode.Compress, leaveOpen: true))
                deflate.Write(raw, 0, raw.Length);
            WriteBe32(zlib, Adler32(raw));

            using var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            var ihdr = new byte[13];
            WriteBe32(ihdr, 0, (uint)width);
            WriteBe32(ihdr, 4, (uint)height);
            ihdr[8] = 16; // bit depth
            ihdr[9] = 2;  // color type: truecolor RGB
            WriteChunk(png, "IHDR", ihdr);
            WriteChunk(png, "IDAT", zlib.ToArray());
            WriteChunk(png, "IEND", Array.Empty<byte>());
            return png.ToArray();
        }

        private static void WriteChunk(Stream stream, string type, byte[] data)
        {
            var typeBytes = Encoding.ASCII.GetBytes(type);
            var crcInput = new byte[typeBytes.Length + data.Length];
            Array.Copy(typeBytes, crcInput, typeBytes.Length);
            Array.Copy(data, 0, crcInput, typeBytes.Length, data.Length);

            WriteBe32(stream, (uint)data.Length);
            stream.Write(crcInput, 0, crcInput.Length);
            WriteBe32(stream, Crc32(crcInput));
        }

        private static void WriteRawChunk(Stream stream, string type, byte[] data)
        {
            WriteBe32(stream, (uint)data.Length);
            stream.Write(Encoding.ASCII.GetBytes(type), 0, 4);
            stream.Write(data, 0, data.Length);
            WriteBe32(stream, 0); // CRC unused by the chunk walker under test
        }

        private static void WriteBe32(Stream stream, uint value)
        {
            stream.WriteByte((byte)(value >> 24));
            stream.WriteByte((byte)(value >> 16));
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)value);
        }

        private static void WriteBe32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        private static uint Crc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (var b in data)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
            return crc ^ 0xFFFFFFFF;
        }

        private static uint Adler32(byte[] data)
        {
            const uint mod = 65521;
            uint a = 1, b = 0;
            foreach (var d in data)
            {
                a = (a + d) % mod;
                b = (b + a) % mod;
            }
            return (b << 16) | a;
        }
    }
}
