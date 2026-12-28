using System;
using System.Collections.Generic;

namespace CameraMonitor.Core
{
    /// <summary>Made-up apps for WUH_SAMPLE (screenshots).</summary>
    public static class SampleData
    {
        public static List<AppUse> Rows(DateTime nowUtc)
        {
            AppUse A(string name, string path, int startedMinutesAgo, int? seconds) => new AppUse
            {
                Name = name,
                Path = path,
                KeyName = path,
                Desktop = path.Contains("\\"),
                Start = nowUtc.AddMinutes(-startedMinutesAgo),
                Stop = seconds == null ? (DateTime?)null : nowUtc.AddMinutes(-startedMinutesAgo).AddSeconds(seconds.Value),
                InUse = seconds == null,
            };
            return Usage.Sort(new[]
            {
                A("Contoso Meetings", @"C:\Program Files\Contoso\Meetings\ContosoMeetings.exe", 12, null),
                A("Windows Camera", @"Microsoft.WindowsCamera_8wekyb3d8bbwe", 190, 74),
                A("Northwind Browser", @"C:\Program Files\Northwind\Browser\browser.exe", 1600, 640),
                A("Fabrikam Video Chat", @"C:\Program Files (x86)\Fabrikam\Chat\Chat.exe", 2900, 2745),
                A("Contoso Scanner", @"Contoso.Scanner_1234abcd", 4500, 38),
            });
        }
    }
}
