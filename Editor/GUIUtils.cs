using UnityEngine;
using UnityEditor;

namespace LLarean.IMG2ETC2
{
    public static class GUIUtils
    {
        private static GUIStyle _richTextStyle;
        private static GUIStyle RichTextStyle =>
            _richTextStyle ??= new GUIStyle(GUI.skin.label) { richText = true, clipping = TextClipping.Clip };

        public static void DrawImageModel(ImageModel model, int imageNumber)
        {
            var color = GetStatusColor(model.ResolutionStatus);
            var resolutionText = GetResolutionText(model);

            using var row = new EditorGUILayout.HorizontalScope();
            GUILayout.Label(
                $"<color={color}>{model.ResolutionStatus}</color> {imageNumber} - {model.FilePath} {resolutionText}",
                RichTextStyle, GUILayout.MinWidth(0), GUILayout.ExpandWidth(true)
            );

            if (GUILayout.Button("Show in Project"))
                ShowImageInProject(model.FilePath);
        }

        internal static void ShowImageInProject(string filePath)
        {
            var assetPath = ProjectPath.ToAssetsRelative(filePath);
            var asset = assetPath == null ? null : AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset == null)
            {
                Debug.LogWarning($"[IMG2ETC2] Could not find the asset in Project: '{filePath}'.");
                return;
            }

            Selection.activeObject = asset;
            EditorUtility.FocusProjectWindow();
            EditorGUIUtility.PingObject(asset);
        }

        /// <summary>Shows batch progress; returns true when the user pressed Cancel.</summary>
        public static bool UpdateResizeProgress(int imageIndex, int listCount, string filePath)
        {
            var info = $"{imageIndex + 1}/{listCount}  {filePath}";
            return EditorUtility.DisplayCancelableProgressBar(GlobalStrings.UtilityName, info,
                (imageIndex + 1) / (float)listCount);
        }

        public static void ClearProgress() => EditorUtility.ClearProgressBar();

        private static string GetStatusColor(ResolutionStatus status) => status switch
        {
            ResolutionStatus.Correct => "green",
            ResolutionStatus.Wrong   => "yellow",
            _                        => "white",
        };

        private static string GetResolutionText(ImageModel model)
        {
            if (model.ResolutionStatus == ResolutionStatus.Wrong)
                return $"<color=white>{model.CurrentResolution} → {model.TargetResolution}</color>";

            if (model.CurrentResolution != model.PreviousResolution)
                return $"<color=white>{model.PreviousResolution} → {model.CurrentResolution}</color>";

            return $"<color=white>{model.CurrentResolution}</color>";
        }
    }
}
