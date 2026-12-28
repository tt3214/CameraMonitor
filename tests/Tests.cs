using System;
using System.Collections.Generic;
using System.Linq;
using CameraMonitor.Core;
using CameraMonitor.Sys;

namespace CameraMonitor.Tests
{
    internal static class Program
    {
        private static int _passed, _failed;
        private static readonly DateTime Now = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Boot = Now.AddDays(-2);

        private static long Ft(DateTime t) => t.ToFileTimeUtc();

        private static AppUse Make(string key, DateTime? start, DateTime? stop, bool desktop = true) =>
            Usage.Build(new RawRecord
            {
                Desktop = desktop, KeyName = key,
                StartTime = start == null ? 0 : Ft(start.Value), StopTime = stop == null ? 0 : Ft(stop.Value),
            }, Boot, (path, d) => path.Split('\\').Last());

        private static int Main(string[] args)
        {
            Run("'#' paths are decoded", () =>
            {
                Assert(Usage.DecodePath("C:#Program Files#Contoso#app.exe") == @"C:\Program Files\Contoso\app.exe");
                Assert(Usage.DecodePath("##server#share#a.exe") == @"\\server\share\a.exe");
                Assert(Usage.DecodePath(null) == "");
                Assert(Make("C:#x#y.exe", Now, Now).Path == @"C:\x\y.exe");
                Assert(Make("Contoso.App_abc", Now, Now, desktop: false).Path == "Contoso.App_abc");
            });
            Run("Only local drive paths are looked at", () =>
            {
                Assert(ConsentStore.IsLocal(@"C:\a.exe"));
                foreach (var bad in new[] { null, "", @"\\server\share\a.exe", "a.exe", "C:a.exe", @"1:\a" })
                    Assert(!ConsentStore.IsLocal(bad), bad ?? "null");
            });
            Run("FILETIME conversion", () =>
            {
                Assert(Usage.FromFileTime(Ft(Now)) == Now);
                Assert(Usage.FromFileTime(0) == null && Usage.FromFileTime(-1) == null && Usage.FromFileTime(long.MaxValue) == null);
                Assert(Usage.FromFileTime(Ft(new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Utc))) == null);
            });
            Run("In use: stop is 0 and started since boot", () =>
            {
                var live = Make("a", Now.AddMinutes(-5), null);
                Assert(live.InUse && !live.Unclosed && live.StatusText == "IN USE" && live.Duration(Now) == TimeSpan.FromMinutes(5));
                var done = Make("b", Now.AddMinutes(-5), Now.AddMinutes(-4));
                Assert(!done.InUse && done.Duration(Now) == TimeSpan.FromMinutes(1) && done.StatusText == "Not in use");
                var stale = Make("c", Boot.AddDays(-1), null);
                Assert(!stale.InUse && stale.Unclosed && stale.Duration(Now) == null);
                Assert(Make("d", null, null) == null);
                var stopOnly = Make("e", null, Now);
                Assert(stopOnly != null && !stopOnly.InUse && stopOnly.Duration(Now) == null);
                Assert(Make("f", Now, Now.AddMinutes(-1)).Duration(Now) == null, "stop before start");
            });
            Run("Sorting: in use first, then newest, then name", () =>
            {
                var list = Usage.Sort(new[]
                {
                    Make("old", Now.AddHours(-9), Now.AddHours(-8)),
                    Make("zed", Now.AddHours(-2), Now.AddHours(-1)),
                    Make("abc", Now.AddHours(-2), Now.AddHours(-1)),
                    Make("live", Now.AddHours(-20), null),
                });
                Assert(string.Join(",", list.Select(a => a.Name)) == "live,abc,zed,old", string.Join(",", list.Select(a => a.Name)));
            });
            Run("Started: new or newer uses only, never on the first look", () =>
            {
                var before = new List<AppUse> { Make("a", Now.AddHours(-1), Now.AddHours(-1)), Make("b", Now.AddHours(-1), null) };
                var now = new List<AppUse>
                {
                    Make("a", Now, null),                                  // started again
                    Make("b", Now.AddHours(-1), null),                     // still running
                    Make("c", Now.AddSeconds(-1), Now),                    // short use between two looks
                };
                Assert(string.Join(",", Usage.Started(before, now).Select(a => a.Name)) == "a,c");
                Assert(Usage.Started(null, now).Count == 0);
                Assert(Usage.Started(now, now).Count == 0);
            });
            Run("Package names become readable", () =>
            {
                Assert(Usage.PackageName("Microsoft.WindowsCamera_8wekyb3d8bbwe") == "Windows Camera", Usage.PackageName("Microsoft.WindowsCamera_8wekyb3d8bbwe"));
                Assert(Usage.PackageName("MSTeams_8wekyb3d8bbwe") == "Microsoft Teams");
                Assert(Usage.PackageName("5319275A.WhatsAppDesktop_cv1g1gvanyjgm") == "WhatsApp");
                Assert(Usage.PackageName("Contoso.XMLViewer_abc") == "Contoso XML Viewer", Usage.PackageName("Contoso.XMLViewer_abc"));
                Assert(Usage.PackageName("") == "");
            });
            Run("Duration, time and summary text", () =>
            {
                Assert(Usage.DurationText(null) == "\u2014");
                Assert(Usage.DurationText(TimeSpan.FromSeconds(59)) == "59 s");
                Assert(Usage.DurationText(TimeSpan.FromSeconds(125)) == "2 min 5 s");
                Assert(Usage.DurationText(TimeSpan.FromMinutes(125)) == "2 h 5 min");
                Assert(Usage.DurationText(TimeSpan.FromHours(50)) == "2 d 2 h");
                Assert(Usage.TimeText(Now, Now).StartsWith("Today ") && Usage.TimeText(Now.AddDays(-1), Now).StartsWith("Yesterday "));
                Assert(Usage.Summary(new[] { Make("app", Now, null) }, Tool.DeviceTitle) == Tool.DeviceTitle + " in use by app");
                Assert(Usage.Summary(new[] { Make("app", Now, Now) }, Tool.DeviceTitle) == "");
            });
            Run("Sample data is made up and consistent", () =>
            {
                var rows = SampleData.Rows(Now);
                Assert(rows.Count > 3 && rows[0].InUse && rows.Count(r => r.InUse) == 1);
                Assert(rows.All(r => !r.Path.Contains(@"\Users\")));
            });

            if (args.Contains("--live"))
                Run("LIVE: the registry record reads and has the expected shape (counts only)", () =>
                {
                    var store = new ConsentStore();
                    var apps = store.Load(ConsentStore.BootTimeUtc());
                    Assert(store.Available, "per-user ConsentStore not found");
                    Assert(apps.All(a => a.Name.Length > 0 && a.Path.Length > 0));
                    Assert(apps.All(a => a.Start == null || a.Start <= DateTime.UtcNow.AddMinutes(5)), "start in the future");
                    Assert(apps.Where(a => a.Desktop).All(a => !a.Path.Contains("#")));
                    Console.WriteLine("    " + Tool.ConsentKey + ": " + apps.Count + " entries (" + apps.Count(a => a.Desktop) + " desktop, " +
                        apps.Count(a => a.Machine) + " machine, " + apps.Count(a => a.InUse) + " in use, " + apps.Count(a => a.Unclosed) + " unclosed)");
                });

            Console.WriteLine(_passed + " passed, " + _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try { test(); _passed++; Console.WriteLine("PASS " + name); }
            catch (Exception ex) { _failed++; Console.WriteLine("FAIL " + name + ": " + ex.Message); }
        }

        private static void Assert(bool condition, string message = "assertion failed")
        {
            if (!condition) throw new Exception(message);
        }
    }
}
