using System;
using NUnit.Framework;
using UnityEngine;
using LLarean.IMG2ETC2;

namespace LLarean.IMG2ETC2.Tests
{
    // FIX_PLAN §1.3: the tool must only touch folders inside the project.
    public class PathValidationTests
    {
        [Test]
        public void IsInsideProject_AssetsFolderAndSubfolders_True()
        {
            var dataPath = Application.dataPath.Replace('\\', '/');

            Assert.IsTrue(ProjectPath.IsInsideProject(dataPath));
            Assert.IsTrue(ProjectPath.IsInsideProject(dataPath + "/Textures"));
            Assert.IsTrue(ProjectPath.IsInsideProject(dataPath + "\\Textures\\Icons"));
        }

        [Test]
        public void IsInsideProject_OutsideOrInvalid_False()
        {
            var dataPath = Application.dataPath.Replace('\\', '/');
            var projectRoot = dataPath.Substring(0, dataPath.Length - "/Assets".Length);

            Assert.IsFalse(ProjectPath.IsInsideProject(projectRoot), "project root itself is outside Assets/");
            Assert.IsFalse(ProjectPath.IsInsideProject(projectRoot + "/AssetsBackup"), "sibling with a lookalike name");
            Assert.IsFalse(ProjectPath.IsInsideProject("C:/Some/Other/Folder"));
            Assert.IsFalse(ProjectPath.IsInsideProject(null));
            Assert.IsFalse(ProjectPath.IsInsideProject(""));
            Assert.IsFalse(ProjectPath.IsInsideProject("   "));
        }

        [Test]
        public void ToAssetsRelative_InsideProject_ConvertsToForwardSlashes()
        {
            var dataPath = Application.dataPath.Replace('\\', '/');

            Assert.AreEqual("Assets", ProjectPath.ToAssetsRelative(dataPath));
            Assert.AreEqual("Assets/Textures", ProjectPath.ToAssetsRelative(dataPath + "/Textures"));
            Assert.AreEqual("Assets/Textures", ProjectPath.ToAssetsRelative(dataPath + "\\Textures"));
        }

        [Test]
        public void ToAssetsRelative_OutsideProject_Null()
        {
            Assert.IsNull(ProjectPath.ToAssetsRelative("C:/Some/Other/Folder"));
            Assert.IsNull(ProjectPath.ToAssetsRelative(null));
        }

        [Test]
        public void AssetsRelative_RejectsTraversalAndNormalizesInsidePaths()
        {
            var outside = Application.dataPath + "/../Outside";
            Assert.IsFalse(ProjectPath.IsInsideProject(outside));
            Assert.IsNull(ProjectPath.ToAssetsRelative(outside));
            Assert.AreEqual("Assets/Retained.png",
                ProjectPath.ToAssetsRelative("Assets/Subfolder/../Retained.png"));
        }
    }
}
