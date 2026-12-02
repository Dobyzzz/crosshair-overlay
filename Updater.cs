// Checks GitHub Releases for a newer version and downloads its installer.
// A release counts when its tag is a version number (e.g. "v1.1.0") newer than AppInfo.Version
// and it has an attached file whose name ends with "Setup.exe".
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Web.Script.Serialization;

namespace CrosshairOverlay
{
    public class UpdateInfo
    {
        public Version Version;
        public string Tag, DownloadUrl, Notes;
    }

    public static class Updater
    {
        public static bool Enabled { get { return !string.IsNullOrEmpty(AppInfo.UpdateRepo); } }

        static Version Parse(string s)
        {
            Version v;
            s = (s ?? "").Trim().TrimStart('v', 'V');
            return Version.TryParse(s, out v) ? v : null;
        }

        // Blocking network call: run it off the UI thread. Returns null when there is no newer version.
        public static UpdateInfo Check()
        {
            if (!Enabled) return null;
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2 (needed by GitHub)
            var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + AppInfo.UpdateRepo + "/releases/latest");
            req.UserAgent = "CrosshairOverlay-Updater";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 15000;
            string json;
            using (WebResponse resp = req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream()))
                json = r.ReadToEnd();

            var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (d == null || !d.ContainsKey("tag_name")) return null;
            Version latest = Parse(d["tag_name"] as string), current = Parse(AppInfo.Version);
            if (latest == null || current == null || latest <= current) return null;

            string url = null;
            object[] assets = d.ContainsKey("assets") ? d["assets"] as object[] : null;
            if (assets != null)
                foreach (object o in assets)
                {
                    var a = o as Dictionary<string, object>;
                    if (a == null) continue;
                    string name = a.ContainsKey("name") ? a["name"] as string : null;
                    if (name != null && name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        url = a["browser_download_url"] as string;
                        break;
                    }
                }
            if (url == null || !url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) return null;
            return new UpdateInfo
            {
                Version = latest,
                Tag = d["tag_name"] as string,
                DownloadUrl = url,
                Notes = d.ContainsKey("body") ? d["body"] as string : ""
            };
        }

        public static string DownloadPath(UpdateInfo u)
        {
            return Path.Combine(Path.GetTempPath(), "CrosshairOverlay-Setup-" + u.Version + ".exe");
        }
    }
}
