using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace LLarean.IMG2ETC2.Tests
{
    public class ShowInProjectTests
    {
        private string _folder;
        private string _assetPath;
        private Texture2D _importedTexture;
        private UnityEngine.Object _previousSelection;

        [SetUp]
        public void SetUp()
        {
            _previousSelection = Selection.activeObject;
            var folderName = $"IMG2ETC2_ShowInProjectTests_{Guid.NewGuid():N}";
            AssetDatabase.CreateFolder("Assets", folderName);
            _folder = $"Assets/{folderName}";
            _assetPath = _folder + "/texture.png";
            var source = new Texture2D(4, 4);
            try
            {
                File.WriteAllBytes(_assetPath, source.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
            AssetDatabase.ImportAsset(_assetPath, ImportAssetOptions.ForceSynchronousImport);
            _importedTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(_assetPath);
            Assert.That(_importedTexture, Is.Not.Null);
        }

        [TearDown]
        public void TearDown()
        {
            Selection.activeObject = _previousSelection;
            AssetDatabase.DeleteAsset(_folder);
        }

        [Test]
        public void ShowImageInProject_AbsolutePath_SelectsTheTexture()
        {
            Selection.activeObject = null;

            GUIUtils.ShowImageInProject(Path.GetFullPath(_assetPath));

            Assert.That(Selection.activeObject, Is.EqualTo(_importedTexture));
        }

        [Test]
        public void ShowImageInProject_MissingFile_KeepsTheSelection()
        {
            Selection.activeObject = _importedTexture;
            LogAssert.Expect(LogType.Warning, new Regex("Could not find the asset in Project"));

            GUIUtils.ShowImageInProject(Path.GetFullPath(_folder + "/missing.png"));

            Assert.That(Selection.activeObject, Is.EqualTo(_importedTexture));
        }
    }
}
