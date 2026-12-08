// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

static class UpdateCheck
{
    public const string Current = "1.0.0";
    public const string LatestApi = "https://api.github.com/repos/MikeGT4/Zini/releases/latest";
    public const string ReleasesPage = "https://github.com/MikeGT4/Zini/releases/latest";

    static int[] Parse(string version)
    {
        Match m = Regex.Match(version ?? "", @"^v?(\d+)\.(\d+)\.(\d+)$");
        if (!m.Success) return null;
        return new int[] { int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value) };
    }

    public static bool IsNewer(string current, string tag)
    {
        int[] a = Parse(current), b = Parse(tag);
        if (a == null || b == null) return false;
        for (int i = 0; i < 3; i++)
            if (b[i] != a[i]) return b[i] > a[i];
        return false;
    }

    public static string FetchLatestTag()
    {
        try
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(LatestApi);
            request.UserAgent = "Zini";
            request.Accept = "application/vnd.github+json";
            request.Timeout = 10000;
            using (WebResponse response = request.GetResponse())
            using (StreamReader reader = new StreamReader(response.GetResponseStream()))
            {
                Match m = Regex.Match(reader.ReadToEnd(), "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value.TrimStart('v') : null;
            }
        }
        catch (Exception) { return null; }
    }
}
