using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LLarean.IMG2ETC2
{
    public class ImageLoader
    {
        private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg",
        };

        public List<ImageModel> LoadImages(string folderPath, bool includeSubfolders, RoundingMode roundingMode)
        {
            var imageModels = new List<ImageModel>();
            var searchOption = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

            foreach (var filePath in Directory.GetFiles(folderPath, "*.*", searchOption))
            {
                var normalizedPath = filePath.Replace("\\", "/");
                if (!IsSupportedExtension(normalizedPath)) continue;

                try
                {
                    imageModels.Add(ImageUtils.GetModel(normalizedPath, roundingMode));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[IMG2ETC2] Skipped '{normalizedPath}': {e.Message}");
                }
            }

            return imageModels;
        }

        private static bool IsSupportedExtension(string path) =>
            SupportedExtensions.Contains(Path.GetExtension(path));
    }
}
