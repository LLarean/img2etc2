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

        private static string FormatResolution(int width, int height) => $"({width},{height})";

        private static ResolutionStatus GetResolutionStatus(int width, int height)
        {
            if (width % 4 != 0) return ResolutionStatus.Wrong;
            if (height % 4 != 0) return ResolutionStatus.Wrong;
            return ResolutionStatus.Correct;
        }
    }
}
