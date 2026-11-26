using System;
using UnityEngine;

namespace LLarean.IMG2ETC2
{
    /// <summary>Validation and conversion helpers for texture folder paths.</summary>
    public static class ProjectPath
    {
        /// <summary>True when the path points inside the project (the Assets/ folder itself or below).</summary>
        public static bool IsInsideProject(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;

            var dataPath = Application.dataPath.Replace('\\', '/');
            var normalized = path.Replace('\\', '/');

            return string.Equals(normalized, dataPath, StringComparison.OrdinalIgnoreCase)
                   || normalized.StartsWith(dataPath + "/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Absolute path → "Assets/..." project path, or null when outside the project.</summary>
        public static string ToAssetsRelative(string path)
        {
            if (!IsInsideProject(path)) return null;

            var dataPath = Application.dataPath.Replace('\\', '/');
            var normalized = path.Replace('\\', '/');

            if (string.Equals(normalized, dataPath, StringComparison.OrdinalIgnoreCase))
                return "Assets";

            return "Assets" + normalized.Substring(dataPath.Length);
        }
    }
}
