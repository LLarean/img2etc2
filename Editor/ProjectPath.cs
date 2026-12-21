using System;
using System.IO;
using UnityEngine;

namespace LLarean.IMG2ETC2
{
    /// <summary>Validation and conversion helpers for texture folder paths.</summary>
    public static class ProjectPath
    {
        /// <summary>True for paths within Assets that do not pass through a symbolic link or junction.</summary>
        public static bool IsInsideProject(string path) => NormalizeInsideProject(path) != null;

        /// <summary>Absolute or project-relative path → "Assets/...", or null for an invalid path.</summary>
        public static string ToAssetsRelative(string path)
        {
            var normalized = NormalizeInsideProject(path);
            return normalized == null ? null : "Assets" + normalized.Substring(AssetsPath.Length);
        }

        private static string AssetsPath => Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');

        internal static string NormalizeInsideProject(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;

            try
            {
                var assets = AssetsPath;
                var project = Path.GetDirectoryName(assets);
                var normalized = Path.GetFullPath(path.Replace('\\', '/'), project).Replace('\\', '/').TrimEnd('/');
                var comparison = Path.DirectorySeparatorChar == '\\'
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                if (!string.Equals(normalized, assets, comparison) &&
                    !normalized.StartsWith(assets + "/", comparison))
                    return null;

                // Check the file and every parent back to Assets, including Assets itself.
                for (var current = normalized; current.Length >= assets.Length;
                     current = current.Substring(0, current.LastIndexOf('/')))
                {
                    if (IsLink(current))
                        return null;
                }

                return normalized;
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException ||
                                          error is IOException || error is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
        }
    }
}
