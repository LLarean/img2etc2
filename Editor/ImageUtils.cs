using UnityEngine;
using System;
using System.IO;

namespace LLarean.IMG2ETC2
{
    public static class ImageUtils
    {
        public static ImageModel GetModel(string filePath, RoundingMode roundingMode)
        {
            var texture = LoadTexture(filePath);
            var status = GetResolutionStatus(texture.width, texture.height);
            var current = FormatResolution(texture.width, texture.height);
            var targetWidth = RoundToMultipleOfFour(texture.width, roundingMode);
            var targetHeight = RoundToMultipleOfFour(texture.height, roundingMode);
            var target = FormatResolution(targetWidth, targetHeight);

            UnityEngine.Object.DestroyImmediate(texture);

            return new ImageModel
            {
                FilePath = filePath,
                ResolutionStatus = status,
                CurrentResolution = current,
                PreviousResolution = current,
                TargetResolution = target,
            };
        }

        public static int RoundToMultipleOfFour(int value, RoundingMode mode) => mode switch
        {
            RoundingMode.Up   => (value + 3) / 4 * 4,
            // ETC2 blocks are 4x4, so the smallest valid dimension is 4 —
            // rounding a 1-3 px side down would produce a zero-size texture.
            RoundingMode.Down => Math.Max(4, value / 4 * 4),
            _                 => value,
        };

        /// <summary>
        /// Copies the source into the target without resampling. Pixels keep their exact
        /// values and positions; when the target is larger (Up) the remaining border is
        /// transparent, when smaller (Down) the overflow is cropped. Anchor is the bottom
        /// left corner, so sprite rects and pivots stay valid.
        /// </summary>
        public static void ResizeTexture(Texture2D source, Texture2D target)
        {
            var sourcePixels = source.GetPixels32();
            var targetPixels = new Color32[target.width * target.height];

            var copyWidth = Math.Min(source.width, target.width);
            var copyHeight = Math.Min(source.height, target.height);
            for (int y = 0; y < copyHeight; y++)
                Array.Copy(sourcePixels, y * source.width, targetPixels, y * target.width, copyWidth);

            target.SetPixels32(targetPixels);
            target.Apply();
        }

        internal static Texture2D LoadTexture(string path)
        {
            var texture = new Texture2D(2, 2);
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new InvalidDataException($"cannot decode image '{path}'");
            }
            return texture;
        }

        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        /// <summary>True for PNG files with a 16-bit channel depth; the pipeline decodes to 8-bit and would lose tone data.</summary>
        internal static bool Is16BitPng(string path)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read);
                if (stream.Length < 26) return false;
                var header = new byte[26];
                if (stream.Read(header, 0, 26) < 26) return false;
                for (int i = 0; i < PngSignature.Length; i++)
                    if (header[i] != PngSignature[i]) return false;
                return header[24] == 16;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>True when the file carries an embedded ICC color profile (iCCP chunk / JPEG APP2) that re-encoding drops.</summary>
        internal static bool HasEmbeddedColorProfile(string path)
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (LooksLikePng(bytes)) return PngHasChunk(bytes, "iCCP");
                if (LooksLikeJpeg(bytes))
                    return ContainsAscii(bytes, "ICC_PROFILE", Math.Min(bytes.Length, 65536));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        private static bool LooksLikePng(byte[] bytes)
        {
            if (bytes.Length < PngSignature.Length) return false;
            for (int i = 0; i < PngSignature.Length; i++)
                if (bytes[i] != PngSignature[i]) return false;
            return true;
        }

        private static bool LooksLikeJpeg(byte[] bytes) =>
            bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;

        private static bool PngHasChunk(byte[] png, string chunkType)
        {
            var offset = 8; // after the signature
            while (offset + 8 <= png.Length)
            {
                var length = ReadBigEndian32(png, offset);
                var type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
                if (type == chunkType) return true;
                if (type == "IEND") return false;

                var next = (long)offset + 12 + length;
                if (next > int.MaxValue || next + 8 > png.Length) return false;
                offset = (int)next;
            }
            return false;
        }

        private static int ReadBigEndian32(byte[] bytes, int offset) =>
            (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

        private static bool ContainsAscii(byte[] bytes, string text, int scanLimit)
        {
            var needle = System.Text.Encoding.ASCII.GetBytes(text);
            var limit = Math.Min(scanLimit, bytes.Length);
            for (int i = 0; i + needle.Length <= limit; i++)
            {
                var match = true;
                for (int j = 0; j < needle.Length; j++)
                    if (bytes[i + j] != needle[j]) { match = false; break; }
                if (match) return true;
            }
            return false;
        }

        private static string FormatResolution(int width, int height) => $"({width},{height})";

        private static ResolutionStatus GetResolutionStatus(int width, int height)
        {
            if (width % 4 != 0) return ResolutionStatus.Wrong;
            if (height % 4 != 0) return ResolutionStatus.Wrong;
            return ResolutionStatus.Correct;
        }
    }
}
