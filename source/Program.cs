using System;
using CameraMonitor.UI;
using WUH.Shared;

namespace CameraMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main() => UtilityForm.RunApp("Camera Monitor", () => new MainForm());
    }
}
