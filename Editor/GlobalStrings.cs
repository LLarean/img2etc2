namespace LLarean.IMG2ETC2
{
    public abstract class GlobalStrings
    {
        public const string UtilityName = "IMG2ETC2";
        public const string Tools = "Tools/";
        public const string FolderPath = "Folder Path:";
        public const string IncludeSubfolders = "Include Subfolders";
        public const string RoundingModeLabel = "Rounding Mode";
        public const string SelectFolder = "Select Folder";
        public const string ResizeImages = "Resize Images";
        public const string ImagesIn = "Images In Selected Folder:";
        public const string ShowAll = "Show All";
        public const string FolderNotFound = "Folder not found.";
        public const string PathOutsideProject = "Only folders inside the project (Assets/) are supported.";
        public const string ResizeDialogTitle = "Resize Images";
        public const string ResizeDialogMessage =
            "About to resize {0} image(s) to dimensions divisible by 4.\n\n" +
            "JPG/JPEG files will be converted to PNG and their source files deleted " +
            "(asset GUIDs and references are preserved).\n\n" +
            "Commit the folder to version control or make a backup before continuing.";
        public const string ResizeDialogAccept = "Resize";
        public const string ResizeDialogCancel = "Cancel";
    }
}