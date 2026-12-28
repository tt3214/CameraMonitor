using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using CameraMonitor.Core;
using Microsoft.Win32;

namespace CameraMonitor.Sys
{
    /// <summary>Reads the usage record Windows keeps. Every key is opened read-only.</summary>
    public sealed class ConsentStore
    {
        private const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
        private const string NonPackaged = "NonPackaged";
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>True if at least one of the per-user keys could be opened.</summary>
        public bool Available { get; private set; }

        public List<RawRecord> Read()
        {
            var list = new List<RawRecord>();
            ReadHive(RegistryHive.CurrentUser, list);
            ReadHive(RegistryHive.LocalMachine, list);
            return list;
        }

        public List<AppUse> Load(DateTime bootUtc)
        {
            var apps = new List<AppUse>();
            foreach (var r in Read())
            {
                var app = Usage.Build(r, bootUtc, NameOf);
                if (app != null) apps.Add(app);
            }
            return Usage.Sort(apps);
        }

        private void ReadHive(RegistryHive hive, List<RawRecord> list)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var key = baseKey.OpenSubKey(Root + Tool.ConsentKey, false))
                {
                    if (key == null) return;
                    if (hive == RegistryHive.CurrentUser) Available = true;
                    var machine = hive == RegistryHive.LocalMachine;
                    foreach (var name in key.GetSubKeyNames())
                    {
                        if (string.Equals(name, NonPackaged, StringComparison.OrdinalIgnoreCase))
                        {
                            using (var np = Open(key, name))
                                if (np != null)
                                    foreach (var exe in np.GetSubKeyNames()) Add(np, exe, true, machine, list);
                        }
                        else Add(key, name, false, machine, list);
                    }
                }
            }
            catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException)
            {
                // Not readable: leave it out.
            }
        }

        private static RegistryKey Open(RegistryKey parent, string name)
        {
            try { return parent.OpenSubKey(name, false); }
            catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException) { return null; }
        }

        private static void Add(RegistryKey parent, string name, bool desktop, bool machine, List<RawRecord> list)
        {
            using (var key = Open(parent, name))
            {
                if (key == null) return;
                var start = key.GetValue("LastUsedTimeStart") is long a ? a : 0;
                var stop = key.GetValue("LastUsedTimeStop") is long b ? b : 0;
                if (start == 0 && stop == 0) return;
                list.Add(new RawRecord { Desktop = desktop, Machine = machine, KeyName = name, StartTime = start, StopTime = stop });
            }
        }

        /// <summary>Friendly name: the exe's description for desktop apps, the package name otherwise. Cached.</summary>
        private string NameOf(string path, bool desktop)
        {
            if (!desktop) return Usage.PackageName(path);
            if (_names.TryGetValue(path, out var known)) return known;
            string name = null;
            var file = path.Substring(path.LastIndexOf('\\') + 1);
            // Network paths are not touched, so looking at the list never goes on the network.
            if (IsLocal(path))
            {
                try
                {
                    var info = FileVersionInfo.GetVersionInfo(path);
                    name = !string.IsNullOrWhiteSpace(info.FileDescription) ? info.FileDescription : info.ProductName;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is SecurityException)
                {
                    // Removed or unreadable file: use the file name.
                }
            }
            if (string.IsNullOrWhiteSpace(name)) name = file;
            return _names[path] = name;
        }

        /// <summary>A path on a drive of this PC (not UNC, not a mapped network drive).</summary>
        public static bool IsLocal(string path)
        {
            if (path == null || path.Length < 3 || path[1] != ':' || path[2] != '\\' || !char.IsLetter(path[0])) return false;
            try { return new DriveInfo(path.Substring(0, 1)).DriveType != DriveType.Network; }
            catch (ArgumentException) { return false; }
        }

        public static DateTime BootTimeUtc() => DateTime.UtcNow - TimeSpan.FromMilliseconds(GetTickCount64());

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();
    }
}
