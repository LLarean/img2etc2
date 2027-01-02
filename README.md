# ![unity](https://img.shields.io/badge/Unity-100000?style=for-the-badge&logo=unity&logoColor=white) IMG2ETC2

[![Releases](https://img.shields.io/github/v/release/llarean/img2etc2)](https://github.com/llarean/img2etc2/releases)
[![Package check](https://github.com/LLarean/img2etc2/actions/workflows/check.yml/badge.svg?branch=main)](https://github.com/LLarean/img2etc2/actions/workflows/check.yml)
[![License: APACHE](https://img.shields.io/badge/License-APACHE-yellow.svg)](https://github.com/LLarean/img2etc2/blob/main/LICENSE.md)
[![CodeFactor](https://www.codefactor.io/repository/github/llarean/img2etc2/badge)](https://www.codefactor.io/repository/github/llarean/img2etc2)
[![Support](https://img.shields.io/badge/support-maintenance_mode-orange)](https://github.com/llarean/img2etc2/graphs/commit-activity)
[![Downloads](https://img.shields.io/github/downloads/llarean/img2etc2/total)](https://github.com/LLarean/img2etc2/releases)
[![Asset Store](https://img.shields.io/badge/Asset_Store-300+_downloads-blue)](https://assetstore.unity.com/preview/315139/1042556)

Resize source textures to dimensions divisible by 4 for ETC2/Crunch workflows in Unity.

> Download the latest stable `.unitypackage` from [GitHub Releases](https://github.com/LLarean/img2etc2/releases/latest).

**Technical details**: ETC2 is a block-based compression format that processes images in 4x4 pixel blocks. Learn more in Unity's [documentation](https://docs.unity3d.com/2023.2/Documentation/Manual/class-TextureImporterOverride.html) or this [technical post](https://unity.com/ru/blog/engine-platform/crunch-compression-of-etc-textures).

## Before resizing

Use a copy of your textures or create a restore point that includes the source images and their Unity `.meta` files. Check the selected folder and **Include subfolders** before running the batch.

The maintenance update limits scanning and writing to the project's `Assets` folder. JPG/JPEG conversion preserves Unity asset references. If a PNG destination already exists or two images would write to the same file, the tool skips those conversions and logs a warning in the Console. It also skips 16-bit PNGs and warns that re-encoding drops embedded ICC profiles.

The v1.7.0 release resamples the entire image. Converting a JPG or JPEG in that release can overwrite an existing PNG with the same name and break Unity asset references.

Check the texture's platform import settings to confirm the compression format.

## Quick Start

The maintenance changes target Unity 2021.2 or later. Unity 2021.2 compatibility still needs verification.

1. In Unity Package Manager, [add the package by Git URL](#installation) using `https://github.com/llarean/img2etc2.git`.
2. Open `Tools > IMG2ETC2`
3. Select the folder that contains the textures you want to resize.
4. Choose rounding mode (Up or Down)
5. Click **Resize Images**.

## INSTALLATION

Use one installation method per Unity project.

- Download the `.unitypackage` from the [latest GitHub release](https://github.com/llarean/img2etc2/releases/latest) and import it into your Unity project. Unity installs the files under `Assets/Tools/IMG2ETC2/`.
- Clone the repository or [download the `main` branch as a ZIP](https://github.com/llarean/img2etc2/archive/refs/heads/main.zip). Copy the `Editor` folder and `Editor.meta` into `Assets/Tools/IMG2ETC2/` in your Unity project.
- The [Unity Asset Store](https://assetstore.unity.com/preview/315139/1042556) package is pending an update. Download the latest version from [GitHub Releases](https://github.com/LLarean/img2etc2/releases/latest).
- In Unity Package Manager, choose the option to add a package from a Git URL and paste the following address:
  - `https://github.com/llarean/img2etc2.git`
- Add the following entry to the `dependencies` object in your project's `Packages/manifest.json`:
  - `"com.llarean.img2etc2": "https://github.com/llarean/img2etc2.git"`

## Resize textures

IMG2ETC2 scans `.png`, `.jpg`, and `.jpeg` files. It accepts both uppercase and lowercase extensions.

1. Open `Tools > IMG2ETC2`.
2. Click **Select Folder** or enter the folder path in the **Folder Path** field.
3. Use **Include subfolders** to scan nested folders as well.
4. Choose **Rounding Mode**. `Up` adds transparent pixels to reach a multiple of 4. `Down` crops to a multiple of 4. Dimensions shorter than 4 pixels grow to 4.
5. Review the images marked **Wrong**. The list shows only those images by default. Enable **Show All** to see every image in the scan.
6. Check the current and target dimensions for each image in the preview (for example, `1920×1081 → 1920×1084`). Use **Show in Project** to select and highlight the file in the **Project** window.
7. Click **Resize Images**. If an image still shows **Wrong**, check the Unity Console for the reason.

![IMG2ETC2 window in the Unity Editor](Preview.png)

## Project Status

The project is in maintenance mode. See [Before resizing](#before-resizing) for known limitations.

**Current maintenance approach:**

- **Bug fixes**: Addressed as reported
- **Minor improvements**: Implemented based on community feedback  
- **New features**: Considered only if there's significant demand

**Need a feature?** Feel free to open an issue with your use case!

## Build and validation

The [package check](https://github.com/LLarean/img2etc2/actions/workflows/check.yml) builds and validates a `.unitypackage` on pull requests and pushes to `main`. Download **IMG2ETC2-unitypackage** from the **Artifacts** section of the workflow run.

Before release, run EditMode tests and import the archive into a clean Unity project. Version `1.8.0` passed 28 EditMode tests on Unity `6000.0.61f1`. The [Unity EditMode workflow](https://github.com/LLarean/img2etc2/actions/workflows/unity-editmode.yml) can also run on demand with a CI license.

[Detailed implementation plan](Documentation~/FIX_PLAN.md)

## Contributing

Contributions are welcome.

- **Bug reports**. Include your Unity version, steps to reproduce the bug, and any relevant Console messages. [Open an issue](https://github.com/llarean/img2etc2/issues).
- **Feature requests**. Open an issue describing the problem you want to solve.
- **Pull requests**: For bug fixes or minor improvements

## Special thanks

[Nintoryan](https://github.com/Nintoryan) (For your inspiration and main idea)

---

If this project helped you, please consider giving it a star.
