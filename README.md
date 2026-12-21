# ![unity](https://img.shields.io/badge/Unity-100000?style=for-the-badge&logo=unity&logoColor=white) IMG2ETC2

[![Releases](https://img.shields.io/github/v/release/llarean/img2etc2)](https://github.com/llarean/img2etc2/releases)
[![Package check](https://github.com/LLarean/img2etc2/actions/workflows/check.yml/badge.svg?branch=main)](https://github.com/LLarean/img2etc2/actions/workflows/check.yml)
[![License: APACHE](https://img.shields.io/badge/License-APACHE-yellow.svg)](https://github.com/LLarean/img2etc2/blob/main/LICENSE.md)
[![CodeFactor](https://www.codefactor.io/repository/github/llarean/img2etc2/badge)](https://www.codefactor.io/repository/github/llarean/img2etc2)
[![Support](https://img.shields.io/badge/support-maintenance_mode-orange)](https://github.com/llarean/img2etc2/graphs/commit-activity)
[![Downloads](https://img.shields.io/github/downloads/llarean/img2etc2/total)](https://github.com/LLarean/img2etc2/releases)
[![Asset Store](https://img.shields.io/badge/Asset_Store-300+_downloads-blue)](https://assetstore.unity.com/preview/315139/1042556)

Resize source textures to dimensions divisible by 4 for ETC2/Crunch workflows in Unity.

> **Maintenance update in progress (December 2026).** The converter is being reworked for safety and precision: destination-conflict protection when converting JPG/JPEG to PNG, preservation of asset GUIDs, importer settings and serialized references, and pixel-exact padding instead of resampling. Before merging the converter changes into `main` or publishing a release, we will review the code and manually verify installation, conversion output, and asset references in Unity. Follow the [pull requests](https://github.com/LLarean/img2etc2/pulls) for progress. The latest stable release remains [v1.7.0](https://github.com/LLarean/img2etc2/releases/tag/v1.7.0).

**Technical details**: ETC2 is a block-based compression format that processes images in 4x4 pixel blocks. Learn more in Unity's [documentation](https://docs.unity3d.com/2023.2/Documentation/Manual/class-TextureImporterOverride.html) or this [technical post](https://unity.com/ru/blog/engine-platform/crunch-compression-of-etc-textures).

## Before resizing

Use a copy of your textures or create a restore point that includes the source images and their Unity `.meta` files. Check the selected folder and **Include subfolders** before running the batch.

Known risks in the v1.7.0 release:

- The current resize operation resamples the entire image. This can change pixel art and sprite sheet alignment.
- Resizing a JPG or JPEG writes a PNG and deletes the source file. This can overwrite an existing PNG with the same name and break Unity references to the original asset.
- The Inspector may show the previous resolution until Unity reimports the file. Check your platform import settings to confirm the actual compression format.

## Quick Start

The maintenance changes target Unity 2021.2 or later. Unity 2021.2 compatibility still needs verification.

1. In Unity Package Manager, [add the package by Git URL](#installation) using `https://github.com/llarean/img2etc2.git`.
2. Open `Tools > IMG2ETC2`
3. Select the folder that contains the textures you want to resize.
4. Choose rounding mode (Up or Down)
5. Click **Resize Images**.

## INSTALLATION

Choose one of the following installation methods:

- Download the `.unitypackage` file from [GitHub Releases](https://github.com/llarean/img2etc2/releases) and import it into your Unity project.
- Clone the repository or [download the `main` branch as a ZIP](https://github.com/llarean/img2etc2/archive/refs/heads/main.zip), then move the files to your Unity project's `Assets` folder.
- Install from the [Unity Asset Store](https://assetstore.unity.com/preview/315139/1042556). The store version may lag behind GitHub releases.
- In Unity Package Manager, choose the option to add a package from a Git URL and paste the following address:
  - `https://github.com/llarean/img2etc2.git`
- Add the following entry to the `dependencies` object in your project's `Packages/manifest.json`:
  - `"com.llarean.img2etc2": "https://github.com/llarean/img2etc2.git"`

## Resize textures

1. Open `Tools > IMG2ETC2`.
2. Click **Select Folder** or enter the folder path in the **Folder Path** field.
3. Use **Include subfolders** to scan nested folders as well.
4. Choose **Rounding Mode**. `Up` rounds each dimension up to a multiple of 4. `Down` rounds it down to a multiple of 4. Dimensions already divisible by 4 stay the same.
5. Review the images marked **Wrong**. The list shows only those images by default. Enable **Show All** to see every image in the scan.
6. Check the current and target dimensions for each image in the preview (for example, `1920×1081 → 1920×1084`).
7. Click **Resize Images**.

![IMG2ETC2 window in the Unity Editor](Preview.png)

## Project Status

The project is in maintenance mode. See [Before resizing](#before-resizing) for known limitations.

**Current maintenance approach:**

- **Bug fixes**: Addressed as reported
- **Minor improvements**: Implemented based on community feedback  
- **New features**: Considered only if there's significant demand

**Need a feature?** Feel free to open an issue with your use case!

## Planned improvements

- Make batch conversion safer by detecting output conflicts before writing and preserving Unity asset references when converting JPEGs.
- Add transparent padding without resampling and cover padding, file conflicts, and asset references with Unity EditMode tests.
- Build and validate the `.unitypackage` on pull requests, then verify that it imports into a clean Unity project before release.

[Detailed implementation plan](Documentation~/FIX_PLAN.md)

## Contributing

Contributions are welcome.

- **Bug reports**: [Open an issue](https://github.com/llarean/img2etc2/issues)
- **Feature requests**. Open an issue describing the problem you want to solve.
- **Pull requests**: For bug fixes or minor improvements

## Special thanks

[Nintoryan](https://github.com/Nintoryan) (For your inspiration and main idea)

---

If this project helped you, please consider giving it a star.
