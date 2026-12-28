namespace CameraMonitor.Core
{
    /// <summary>What this monitor watches. The rest of the code does not depend on the device.</summary>
    public static class Tool
    {
        public const string AppName = "Camera Monitor";
        public const string ConsentKey = "webcam";   // subkey of the Windows ConsentStore
        public const string Device = "camera";
        public const string DeviceTitle = "Camera";
        public const string Subtitle = "See which apps are using your camera (webcam) now, and which used it recently.";
        public const string SettingsUri = "ms-settings:privacy-webcam";
        public const string SettingsButton = "Camera privacy settings";
    }
}
