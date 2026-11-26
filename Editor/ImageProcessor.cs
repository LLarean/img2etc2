using UnityEngine;
using UnityEditor;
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
            var dataLossSkips = FindDataLossSkips(imageModels);
            var profileWarnings = FindProfileWarnings(imageModels);

            // Batch all asset operations: intermediate states (a .png path holding
            // old bytes, a moved .meta) must not be picked up by an auto-refresh.
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < imageModels.Count; i++)
                {
                    var model = imageModels[i];
                    if (model.ResolutionStatus == ResolutionStatus.Wrong)
                        ProcessModel(model, roundingMode, conflictingOutputs, dataLossSkips, profileWarnings);

                    if (GUIUtils.UpdateResizeProgress(i, imageModels.Count, model.FilePath))
                    {
                        Debug.LogWarning("[IMG2ETC2] Resize cancelled by the user.");
                        break;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                GUIUtils.ClearProgress();
            }
        }

        private void ProcessModel(ImageModel model, RoundingMode roundingMode,
                                  HashSet<string> conflictingOutputs,
                                  Dictionary<string, string> dataLossSkips,
                                  Dictionary<string, string> profileWarnings)
        {
            if (dataLossSkips.TryGetValue(model.FilePath, out var dataLossReason))
            {
                Debug.LogWarning($"[IMG2ETC2] Skipped {model.FilePath}: {dataLossReason}.");
                return;
            }

            var outputPath = Path.ChangeExtension(model.FilePath, ".png");
            if (conflictingOutputs.Contains(outputPath))
            {
                Debug.LogWarning($"[IMG2ETC2] Skipped {model.FilePath}: destination '{outputPath}' " +
                                 "already exists or is claimed by another file in this batch.");
                return;
            }

            if (profileWarnings.TryGetValue(model.FilePath, out var profileNote))
                Debug.LogWarning($"[IMG2ETC2] {model.FilePath}: {profileNote}.");

            try
            {
                ResizeImage(model, roundingMode);
            }
            catch (Exception e)
            {
                Debug.LogError($"[IMG2ETC2] Failed to process '{model.FilePath}': {e.Message}");
            }
        }

        /// <summary>16-bit PNGs would be silently decoded to 8-bit — skip them instead of losing tone data.</summary>
        private static Dictionary<string, string> FindDataLossSkips(List<ImageModel> imageModels)
        {
            var skips = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var model in imageModels)
            {
                if (model.ResolutionStatus != ResolutionStatus.Wrong) continue;
                if (ImageUtils.Is16BitPng(model.FilePath))
                    skips[model.FilePath] = "16-bit PNG would be converted to 8-bit, losing tone data";
            }
            return skips;
        }

        /// <summary>Re-encoding drops embedded ICC color profiles; warn so the loss is a conscious trade-off.</summary>
        private static Dictionary<string, string> FindProfileWarnings(List<ImageModel> imageModels)
        {
            var warnings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var model in imageModels)
            {
                if (model.ResolutionStatus != ResolutionStatus.Wrong) continue;
                if (ImageUtils.HasEmbeddedColorProfile(model.FilePath))
                    warnings[model.FilePath] = "embedded color profile will not be preserved in the re-encoded file";
            }
            return warnings;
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

            if (roundingMode == RoundingMode.Down)
                WarnIfSpritesCropped(model.FilePath, newWidth, newHeight);

            ImageUtils.ResizeTexture(original, resized);
            var converted = SaveAsPng(model, resized);
            if (converted)
                UpdateModel(model, newWidth, newHeight);
            DestroyTextures(original, resized);
        }

        /// <summary>
        /// Down mode crops the image; sprites whose rects fall outside the new bounds
        /// would be silently cut, so list them in the console.
        /// </summary>
        private static void WarnIfSpritesCropped(string filePath, int newWidth, int newHeight)
        {
            var rel = ToAssetsRelativePath(filePath);
            if (rel == null) return;
            if (AssetImporter.GetAtPath(rel) is not TextureImporter importer) return;
            if (importer.spriteImportMode != SpriteImportMode.Multiple) return;

            foreach (var sprite in importer.spritesheet)
            {
                if (sprite.rect.xMax > newWidth || sprite.rect.yMax > newHeight)
                    Debug.LogWarning($"[IMG2ETC2] Sprite '{sprite.name}' in '{rel}' extends beyond the " +
                                     $"cropped size ({newWidth}x{newHeight}) and will be cut off.");
            }
        }

        /// <summary>Writes the resized texture; returns false when the file could not be saved.</summary>
        private bool SaveAsPng(ImageModel model, Texture2D resized)
        {
            var pngPath = Path.ChangeExtension(model.FilePath, ".png");
            var pngBytes = resized.EncodeToPNG();

            if (string.Equals(model.FilePath, pngPath, StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllBytes(pngPath, pngBytes);
                return true;
            }

            var converted = ConvertToPng(model.FilePath, pngPath, pngBytes);
            if (converted)
                model.FilePath = pngPath;
            return converted;
        }

        /// <summary>
        /// Converts a JPG/JPEG file to PNG; returns false when the source could not be
        /// converted (it is then restored on disk and stays as-is). Inside the project the
        /// original .meta is moved onto the new file, so its GUID, importer settings and all
        /// serialized references (materials, prefabs, sprite slices) survive. Outside the
        /// project there is no AssetDatabase to keep in sync, so the source is simply replaced.
        /// </summary>
        private static bool ConvertToPng(string sourcePath, string pngPath, byte[] pngBytes)
        {
            var sourceRel = ToAssetsRelativePath(sourcePath);
            var pngRel = ToAssetsRelativePath(pngPath);

            if (sourceRel == null || pngRel == null)
            {
                File.WriteAllBytes(pngPath, pngBytes);
                File.Delete(sourcePath);
                return true;
            }

            var sourceBytes = File.ReadAllBytes(sourcePath);
            var metaPath = sourcePath + ".meta";
            var metaBytes = File.Exists(metaPath) ? File.ReadAllBytes(metaPath) : null;

            try
            {
                File.WriteAllBytes(pngPath, pngBytes);
                if (metaBytes != null)
                    File.WriteAllBytes(pngPath + ".meta", metaBytes);

                AssetDatabase.ImportAsset(pngRel, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.DeleteAsset(sourceRel);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[IMG2ETC2] Failed to convert '{sourcePath}' to PNG: {e.Message}. " +
                               "The source file was restored.");
                RestoreSource(sourcePath, pngPath, sourceBytes, metaPath, metaBytes);
                return false;
            }
        }

        private static void RestoreSource(string sourcePath, string pngPath,
                                          byte[] sourceBytes, string metaPath, byte[] metaBytes)
        {
            try
            {
                if (File.Exists(pngPath))
                    File.Delete(pngPath);
                var orphanMeta = pngPath + ".meta";
                if (File.Exists(orphanMeta))
                    File.Delete(orphanMeta);

                File.WriteAllBytes(sourcePath, sourceBytes);
                if (metaBytes != null)
                    File.WriteAllBytes(metaPath, metaBytes);

                var sourceRel = ToAssetsRelativePath(sourcePath);
                if (sourceRel != null)
                    AssetDatabase.ImportAsset(sourceRel, ImportAssetOptions.ForceSynchronousImport);
            }
            catch (Exception restoreException)
            {
                Debug.LogError($"[IMG2ETC2] Failed to restore '{sourcePath}': {restoreException.Message}. " +
                               "Restore it from version control or backup.");
            }
        }

        /// <summary>
        /// Absolute disk path → "Assets/..." project path, or null when outside the project.
        /// </summary>
        private static string ToAssetsRelativePath(string absolutePath) =>
            ProjectPath.ToAssetsRelative(absolutePath);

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
