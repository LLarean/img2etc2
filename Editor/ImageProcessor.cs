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
            var candidates = new List<ImageModel>();
            foreach (var model in imageModels)
            {
                if (model.ResolutionStatus != ResolutionStatus.Wrong) continue;
                var path = ProjectPath.NormalizeInsideProject(model.FilePath);
                if (path == null)
                {
                    Debug.LogWarning($"[IMG2ETC2] Skipped '{model.FilePath}': path must stay inside Assets.");
                    continue;
                }
                model.FilePath = path;
                candidates.Add(model);
            }
            if (candidates.Count == 0) return;

            var conflictingOutputs = FindConflictingOutputs(candidates);
            var dataLossSkips = FindDataLossSkips(candidates);
            var profileWarnings = FindProfileWarnings(candidates);

            // Batch all asset operations: intermediate states (a .png path holding
            // old bytes, a moved .meta) must not be picked up by an auto-refresh.
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    var model = candidates[i];
                    if (GUIUtils.UpdateResizeProgress(i, candidates.Count, model.FilePath))
                    {
                        Debug.LogWarning("[IMG2ETC2] Resize cancelled by the user.");
                        break;
                    }
                    ProcessModel(model, roundingMode, conflictingOutputs, dataLossSkips, profileWarnings);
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

            var outputPath = GetOutputPath(model.FilePath);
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
                var outputPath = GetOutputPath(model.FilePath);
                if (outputPath == model.FilePath)
                    continue; // a .png source resized in place — its own file, no collision

                if (claimed.ContainsKey(outputPath) || File.Exists(outputPath))
                    conflicting.Add(outputPath);
                else
                    claimed[outputPath] = model.FilePath;
            }

            return conflicting;
        }

        private static string GetOutputPath(string path) =>
            string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase)
                ? path : Path.ChangeExtension(path, ".png");

        private void ResizeImage(ImageModel model, RoundingMode roundingMode)
        {
            Texture2D original = null;
            Texture2D resized = null;
            try
            {
                original = ImageUtils.LoadTexture(model.FilePath);
                var newWidth = ImageUtils.RoundToMultipleOfFour(original.width, roundingMode);
                var newHeight = ImageUtils.RoundToMultipleOfFour(original.height, roundingMode);
                resized = new Texture2D(newWidth, newHeight, TextureFormat.ARGB32, false);

                if (roundingMode == RoundingMode.Down)
                    WarnIfSpritesCropped(model.FilePath, newWidth, newHeight);

                ImageUtils.ResizeTexture(original, resized);
                SaveAsPng(model, resized);
                UpdateModel(model, newWidth, newHeight);
            }
            finally
            {
                DestroyTextures(original, resized);
            }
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

        private static void SaveAsPng(ImageModel model, Texture2D resized)
        {
            var sourcePath = ProjectPath.NormalizeInsideProject(model.FilePath);
            if (sourcePath == null)
                throw new IOException("Source path must stay inside Assets.");
            var pngPath = GetOutputPath(sourcePath);
            var pngBytes = resized.EncodeToPNG();

            if (sourcePath == pngPath)
            {
                File.WriteAllBytes(pngPath, pngBytes);
                return;
            }

            ConvertToPng(sourcePath, pngPath, pngBytes, ImportAsset, AssetDatabase.DeleteAsset);
            model.FilePath = pngPath;
        }

        private static void ImportAsset(string path) =>
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        internal static void ConvertToPng(string sourcePath, string pngPath, byte[] pngBytes,
                                          Action<string> importAsset, Func<string, bool> deleteAsset)
        {
            sourcePath = ProjectPath.NormalizeInsideProject(sourcePath);
            pngPath = ProjectPath.NormalizeInsideProject(pngPath);
            var sourceRel = ToAssetsRelativePath(sourcePath);
            var pngRel = ToAssetsRelativePath(pngPath);
            if (sourceRel == null || pngRel == null ||
                !ProjectPath.IsInsideProject(sourcePath + ".meta") ||
                !ProjectPath.IsInsideProject(pngPath + ".meta"))
                throw new IOException("Conversion paths must stay inside Assets.");

            var sourceBytes = File.ReadAllBytes(sourcePath);
            var sourceMeta = sourcePath + ".meta";
            var pngMeta = pngPath + ".meta";
            var metaBytes = File.ReadAllBytes(sourceMeta);
            var createdPng = false;
            var createdMeta = false;
            var attemptedDeletion = false;

            try
            {
                WriteNewFile(pngPath, pngBytes, ref createdPng);
                WriteNewFile(pngMeta, metaBytes, ref createdMeta);
                importAsset(pngRel);
                attemptedDeletion = true;
                if (!deleteAsset(sourceRel))
                    throw new IOException($"Unity could not delete '{sourceRel}'.");
            }
            catch (Exception e)
            {
                try
                {
                    if (attemptedDeletion && !File.Exists(sourcePath))
                        File.WriteAllBytes(sourcePath, sourceBytes);
                    if (attemptedDeletion && !File.Exists(sourceMeta))
                        File.WriteAllBytes(sourceMeta, metaBytes);
                    if (createdPng)
                        File.Delete(pngPath);
                    if (createdMeta)
                        File.Delete(pngMeta);
                    if (attemptedDeletion)
                        importAsset(sourceRel);
                }
                catch (Exception restoreException)
                {
                    throw new IOException($"{e.Message} Rollback failed: {restoreException.Message}", e);
                }
                throw;
            }
        }

        private static void WriteNewFile(string path, byte[] bytes, ref bool created)
        {
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            created = true;
            file.Write(bytes, 0, bytes.Length);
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
