using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CameraMonitor.Core
{
    /// <summary>One subkey of the Windows ConsentStore, as read.</summary>
    public sealed class RawRecord
    {
        public bool Desktop;       // under NonPackaged
        public bool Machine;       // from HKLM
        public string KeyName;
        public long StartTime, StopTime; // FILETIME, 0 = not recorded
    }

    public sealed class AppUse
    {
        public bool Desktop, Machine;
        public string KeyName;
        public string Name;
        public string Path;        // exe path for desktop apps, package family name otherwise
        public DateTime? Start, Stop; // UTC
        public bool InUse;
        public bool Unclosed;      // no stop time, but it started before this PC last booted

        public string Id => (Machine ? "M" : "U") + "|" + KeyName;
        public string StatusText => InUse ? "IN USE" : Unclosed ? "Stop not recorded" : "Not in use";
        public DateTime LastActivity => Max(Start, Stop);
        public TimeSpan? Duration(DateTime nowUtc)
        {
            if (Start == null) return null;
            if (InUse) return nowUtc >= Start ? nowUtc - Start.Value : TimeSpan.Zero;
            return Stop >= Start ? Stop - Start : null;
        }

        private static DateTime Max(DateTime? a, DateTime? b)
        {
            var x = a ?? DateTime.MinValue;
            var y = b ?? DateTime.MinValue;
            return x > y ? x : y;
        }
    }

    public static class Usage
    {
        /// <summary>Exe path from a NonPackaged key name: Windows stores '\' as '#'.</summary>
        public static string DecodePath(string keyName) => (keyName ?? "").Replace('#', '\\');

        public static DateTime? FromFileTime(long value)
        {
            if (value <= 0 || value > DateTime.MaxValue.ToFileTimeUtc()) return null;
            var t = DateTime.FromFileTimeUtc(value);
            return t.Year < 2000 ? (DateTime?)null : t;
        }

        /// <summary>
        /// Windows writes a start time and a stop time of 0 while an app is using the device. A crash or power cut
        /// can leave that 0 behind, so a start from before the last boot is not treated as "in use now".
        /// Returns null when the key never recorded any use.
        /// </summary>
        public static AppUse Build(RawRecord r, DateTime bootUtc, Func<string, bool, string> nameOf)
        {
            var start = FromFileTime(r.StartTime);
            var stop = FromFileTime(r.StopTime);
            if (start == null && stop == null) return null;
            var open = start != null && r.StopTime == 0;
            var stale = open && start.Value < bootUtc.AddMinutes(-2);
            var path = r.Desktop ? DecodePath(r.KeyName) : r.KeyName;
            return new AppUse
            {
                Desktop = r.Desktop,
                Machine = r.Machine,
                KeyName = r.KeyName,
                Path = path,
                Name = Clean(nameOf(path, r.Desktop)),
                Start = start,
                Stop = stop,
                InUse = open && !stale,
                Unclosed = stale,
            };
        }

        /// <summary>In use first, then the most recently used, then by name.</summary>
        public static List<AppUse> Sort(IEnumerable<AppUse> apps) => apps
            .OrderByDescending(a => a.InUse)
            .ThenByDescending(a => a.LastActivity)
            .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        /// <summary>
        /// Uses that began since the previous look: a new start time, or newly in use.
        /// A use that started and ended between two looks counts too.
        /// </summary>
        public static List<AppUse> Started(IReadOnlyCollection<AppUse> before, IEnumerable<AppUse> now)
        {
            if (before == null) return new List<AppUse>(); // first look: nothing has "just started"
            var old = new Dictionary<string, AppUse>();
            foreach (var a in before) old[a.Id] = a;
            return now.Where(a => a.Start != null && !a.Unclosed &&
                    (!old.TryGetValue(a.Id, out var o) || o.Start == null || a.Start > o.Start))
                .ToList();
        }

        /// <summary>A readable name from a package family name such as Microsoft.WindowsCamera_8wekyb3d8bbwe.</summary>
        public static string PackageName(string familyName)
        {
            var name = familyName ?? "";
            var underscore = name.LastIndexOf('_');
            if (underscore > 0) name = name.Substring(0, underscore);
            var parts = name.Split('.').ToList();
            while (parts.Count > 1 && (parts[0] == "Microsoft" || parts[0] == "MicrosoftWindows" || parts[0] == "Windows" || parts[0].All(char.IsDigit) || IsPublisherId(parts[0])))
                parts.RemoveAt(0);
            name = string.Join(" ", parts);
            if (name == "MSTeams") return "Microsoft Teams";
            if (name.EndsWith("WhatsAppDesktop", StringComparison.Ordinal)) return "WhatsApp";

            var sb = new StringBuilder();
            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];
                if (i > 0 && char.IsUpper(c) && name[i - 1] != ' ' &&
                    (char.IsLower(name[i - 1]) || (char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1]))))
                    sb.Append(' ');
                sb.Append(c);
            }
            return sb.Length == 0 ? familyName : sb.ToString();
        }

        private static bool IsPublisherId(string s) =>
            s.Length >= 7 && s.Any(char.IsDigit) && s.All(c => char.IsDigit(c) || (c >= 'A' && c <= 'F'));

        private static string Clean(string s) => new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();

        public static string TimeText(DateTime? utc, DateTime nowUtc)
        {
            if (utc == null) return "\u2014";
            var local = utc.Value.ToLocalTime();
            var today = nowUtc.ToLocalTime().Date;
            if (local.Date == today) return "Today " + local.ToString("HH:mm:ss");
            if (local.Date == today.AddDays(-1)) return "Yesterday " + local.ToString("HH:mm");
            return local.ToString("d MMM yyyy HH:mm");
        }

        public static string DurationText(TimeSpan? d)
        {
            if (d == null) return "\u2014";
            var t = d.Value;
            if (t.TotalSeconds < 60) return (int)t.TotalSeconds + " s";
            if (t.TotalMinutes < 60) return t.Minutes + " min " + t.Seconds + " s";
            if (t.TotalHours < 24) return t.Hours + " h " + t.Minutes + " min";
            return (int)t.TotalDays + " d " + t.Hours + " h";
        }

        /// <summary>"Camera in use by A, B", or "" when nothing is using it.</summary>
        public static string Summary(IEnumerable<AppUse> apps, string device)
        {
            var names = apps.Where(a => a.InUse).Select(a => a.Name).Distinct().ToList();
            return names.Count == 0 ? "" : device + " in use by " + string.Join(", ", names);
        }
    }
}
