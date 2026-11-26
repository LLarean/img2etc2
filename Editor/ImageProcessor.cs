using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;

namespace LLarean.IMG2ETC2
{
    public class ImageProcessor
    {
        public void ResizeImages(List<ImageModel> imageModels, RoundingMode roundingMode)
        {
            var conflictingOutputs = FindConflictingOutputs(imageModels);

            for (int i = 0; i < imageModels.Count; i++)
            {
                var model = imageModels[i];
                if (model.ResolutionStatus == ResolutionStatus.Wrong)
                {
                    var outputPath = Path.ChangeExtension(model.FilePath, ".png");
                    if (conflictingOutputs.Contains(outputPath))
                    {
                        Debug.LogWarning($"[IMG2ETC2] Skipped {model.FilePath}: destination '{outputPath}' " +
                                         "already exists or is claimed by another file in this batch.");
                    }
                    else
                    {
                        ResizeImage(model, roundingMode);
                    }
                }

                GUIUtils.UpdateResizeProgress(i, imageModels.Count, model.FilePath);
            }

            GUIUtils.ClearProgress();
        }

        /// <summary>
        /// Finds PNG destinations that must not be written: claimed by several sources in the
        /// batch or already present on disk. Such writes would silently destroy existing files
        /// (e.g. sample.jpg overwriting a valid sample.png). Case-insensitive — matching the
        /// behaviour of the dominant target file systems (Windows, default macOS).
        /// </summary>
        private static HashSet<string> FindConflictingOutputs(List<ImageModel> imageModels)
        {
            var claimed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var conflicting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var model in imageModels)
            {
                if (model.ResolutionStatus != ResolutionStatus.Wrong) continue;

                var outputPath = Path.ChangeExtension(model.FilePath, ".png");
                if (string.Equals(outputPath, model.FilePath, StringComparison.OrdinalIgnoreCase))
                    continue; // a .png source resized in place — its own file, no collision

                if (claimed.ContainsKey(outputPath) || File.Exists(outputPath))
                    conflicting.Add(outputPath);
                else
                    claimed[outputPath] = model.FilePath;
            }

            return conflicting;
        }

        private void ResizeImage(ImageModel model, RoundingMode roundingMode)
        {
            var original = ImageUtils.LoadTexture(model.FilePath);
            var newWidth = ImageUtils.RoundToMultipleOfFour(original.width, roundingMode);
            var newHeight = ImageUtils.RoundToMultipleOfFour(original.height, roundingMode);
            var resized = new Texture2D(newWidth, newHeight, TextureFormat.ARGB32, false);

            ImageUtils.ResizeTexture(original, resized);
            SaveAsPng(model, resized);
            UpdateModel(model, newWidth, newHeight);
            DestroyTextures(original, resized);
        }

        private void SaveAsPng(ImageModel model, Texture2D resized)
        {
            var pngPath = Path.ChangeExtension(model.FilePath, ".png");
            File.WriteAllBytes(pngPath, resized.EncodeToPNG());

            if (!string.Equals(model.FilePath, pngPath, System.StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(model.FilePath);
                model.FilePath = pngPath;
            }
        }

        private void UpdateModel(ImageModel model, int newWidth, int newHeight)
        {
            model.PreviousResolution = model.CurrentResolution;
            model.CurrentResolution = $"({newWidth},{newHeight})";
            model.TargetResolution = model.CurrentResolution;
            model.ResolutionStatus = ResolutionStatus.Correct;
        }

        private void DestroyTextures(params Texture2D[] textures)
        {
            foreach (var texture in textures)
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
