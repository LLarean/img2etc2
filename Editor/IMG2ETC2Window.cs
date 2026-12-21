using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.IO;

namespace LLarean.IMG2ETC2
{
    public class IMG2ETC2Window : EditorWindow
    {
        private readonly ImageLoader _imageLoader = new();
        private readonly ImageProcessor _imageProcessor = new();

        private List<ImageModel> _imageModels = new();
        private string _folderPath = string.Empty;
        private bool _includeSubfolders = true;
        private RoundingMode _roundingMode = RoundingMode.Up;
        private bool _showAllImages = false;
        private Vector2 _scrollPosition;

        private bool IsFolderValid => Directory.Exists(_folderPath) && ProjectPath.IsInsideProject(_folderPath);

        private const string FolderPathKey = GlobalStrings.UtilityName + ".FolderPath";
        private const string IncludeSubfoldersKey = GlobalStrings.UtilityName + ".IncludeSubfolders";
        private const string RoundingModeKey = GlobalStrings.UtilityName + ".RoundingMode";

        [MenuItem(GlobalStrings.Tools + GlobalStrings.UtilityName)]
        private static void ShowWindow() => GetWindow<IMG2ETC2Window>(GlobalStrings.UtilityName);

        private void OnEnable()
        {
            _folderPath = EditorPrefs.GetString(FolderPathKey, Application.dataPath);
            _includeSubfolders = EditorPrefs.GetBool(IncludeSubfoldersKey, true);
            _roundingMode = (RoundingMode)EditorPrefs.GetInt(RoundingModeKey, (int)RoundingMode.Up);
            LoadImages();
        }

        private void OnDisable()
        {
            EditorPrefs.SetString(FolderPathKey, _folderPath);
            EditorPrefs.SetBool(IncludeSubfoldersKey, _includeSubfolders);
            EditorPrefs.SetInt(RoundingModeKey, (int)_roundingMode);
        }

        private void OnGUI()
        {
            DrawFolderSettings();
            DrawActionButtons();
            DrawImageList();
        }

        private void DrawFolderSettings()
        {
            EditorGUI.BeginChangeCheck();
            _folderPath = EditorGUILayout.DelayedTextField(GlobalStrings.FolderPath, _folderPath);
            _includeSubfolders = EditorGUILayout.Toggle(GlobalStrings.IncludeSubfolders, _includeSubfolders);
            _roundingMode = (RoundingMode)EditorGUILayout.EnumPopup(GlobalStrings.RoundingModeLabel, _roundingMode);
            if (EditorGUI.EndChangeCheck())
                LoadImages();

            if (GUILayout.Button(GlobalStrings.SelectFolder))
                SelectFolder();

            if (!string.IsNullOrEmpty(_folderPath) && !IsFolderValid)
                EditorGUILayout.HelpBox(ValidationMessage(), MessageType.Error);
        }

        private string ValidationMessage()
        {
            if (!Directory.Exists(_folderPath)) return GlobalStrings.FolderNotFound;
            return GlobalStrings.PathOutsideProject;
        }

        private void DrawActionButtons()
        {
            if (_imageModels.Count == 0) return;

            GUILayout.Space(10);

            using (new EditorGUI.DisabledScope(!IsFolderValid))
            {
                if (GUILayout.Button(GlobalStrings.ResizeImages))
                    ResizeImagesWithConfirmation();
            }
        }

        private void ResizeImagesWithConfirmation()
        {
            var message = string.Format(GlobalStrings.ResizeDialogMessage, CountWrong());
            if (!EditorUtility.DisplayDialog(GlobalStrings.ResizeDialogTitle, message,
                    GlobalStrings.ResizeDialogAccept, GlobalStrings.ResizeDialogCancel))
                return;

            _imageProcessor.ResizeImages(_imageModels, _roundingMode);
        }

        private void DrawImageList()
        {
            if (_imageModels.Count == 0) return;

            GUILayout.Space(10);
            DrawListHeader();

            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);

            int displayNumber = 1;
            for (int i = 0; i < _imageModels.Count; i++)
            {
                var model = _imageModels[i];
                if (_showAllImages || model.ResolutionStatus == ResolutionStatus.Wrong)
                    GUIUtils.DrawImageModel(model, displayNumber++);
            }

            if (displayNumber == 1)
                GUILayout.Label("All images are correct.", EditorStyles.centeredGreyMiniLabel);

            GUILayout.EndScrollView();
        }

        private void DrawListHeader()
        {
            var wrongCount = CountWrong();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(GlobalStrings.ImagesIn, EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            _showAllImages = EditorGUILayout.ToggleLeft(GlobalStrings.ShowAll, _showAllImages, GUILayout.Width(80));
            EditorGUILayout.EndHorizontal();

            GUILayout.Label(
                $"{wrongCount} Wrong  ·  {_imageModels.Count - wrongCount} Correct  ·  {_imageModels.Count} Total",
                EditorStyles.miniLabel
            );
        }

        private int CountWrong()
        {
            int count = 0;
            foreach (var model in _imageModels)
                if (model.ResolutionStatus == ResolutionStatus.Wrong)
                    count++;
            return count;
        }

        private void SelectFolder()
        {
            var path = EditorUtility.OpenFolderPanel(GlobalStrings.SelectFolder, _folderPath, "");
            if (!string.IsNullOrEmpty(path))
            {
                _folderPath = path;
                LoadImages();
            }
        }

        private void LoadImages()
        {
            if (!IsFolderValid)
            {
                _imageModels = new List<ImageModel>();
                return;
            }

            _imageModels = _imageLoader.LoadImages(_folderPath, _includeSubfolders, _roundingMode);
        }
    }
}
