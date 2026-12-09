// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

static class UpdateCheck
{
    public const string Current = "1.2.0";
    public const string LatestApi = "https://api.github.com/repos/MikeGT4/Zini/releases/latest";
    public const string OldName = "Zini.old.exe";

    static string Api { get { string o = Environment.GetEnvironmentVariable("ZINI_UPDATE_API"); return string.IsNullOrEmpty(o) ? LatestApi : o; } }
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

    static string FetchJson()
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(Api);
        request.UserAgent = "Zini";
        request.Accept = "application/vnd.github+json";
        request.Timeout = 10000;
        using (WebResponse response = request.GetResponse())
        using (StreamReader reader = new StreamReader(response.GetResponseStream()))
            return reader.ReadToEnd();
    }

    public static string FetchLatestTag()
    {
        try { ReleaseInfo r = ParseRelease(FetchJson(), "Zini.exe"); return r == null ? null : r.Tag; }
        catch (Exception) { return null; }
    }

    public static ReleaseInfo FetchLatest()
    {
        try { return ParseRelease(FetchJson(), "Zini.exe"); }
        catch (Exception) { return null; }
    }

    public static ReleaseInfo ParseRelease(string json, string assetName)
    {
        Match tag = Regex.Match(json ?? "", "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
        if (!tag.Success) return null;
        ReleaseInfo r = new ReleaseInfo { Tag = tag.Groups[1].Value.TrimStart('v') };
        Match name = Regex.Match(json, "\"name\"\\s*:\\s*\"" + Regex.Escape(assetName) + "\"");
        if (!name.Success) return r;
        int end = json.IndexOf("\"name\"", name.Index + name.Length, StringComparison.Ordinal);
        string part = end < 0 ? json.Substring(name.Index) : json.Substring(name.Index, end - name.Index);
        Match digest = Regex.Match(part, "\"digest\"\\s*:\\s*\"sha256:([0-9a-fA-F]{64})\"");
        Match url = Regex.Match(part, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+)\"");
        if (digest.Success) r.Sha256 = digest.Groups[1].Value.ToLowerInvariant();
        if (url.Success) r.Url = url.Groups[1].Value;
        return r;
    }

    public static bool Sha256Matches(string path, string hex)
    {
        if (string.IsNullOrEmpty(hex) || !File.Exists(path)) return false;
        using (SHA256 sha = SHA256.Create())
        using (FileStream f = File.OpenRead(path))
        {
            string got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            return got == hex.ToLowerInvariant();
        }
    }

    public static string Install(string downloaded, string target)
    {
        string old = Path.Combine(Path.GetDirectoryName(target), OldName);
        try
        {
            if (File.Exists(old)) File.Delete(old);
            File.Move(target, old);
        }
        catch (Exception e) { return e.Message; }
        try
        {
            File.Move(downloaded, target);
            return null;
        }
        catch (Exception e)
        {
            try { if (!File.Exists(target)) File.Move(old, target); } catch (Exception) { }
            return e.Message;
        }
    }

    public static bool RemoveOld(string target)
    {
        try
        {
            string old = Path.Combine(Path.GetDirectoryName(target), OldName);
            if (File.Exists(old)) File.Delete(old);
            return true;
        }
        catch (Exception) { return false; }
    }
}

sealed class ReleaseInfo
{
    public string Tag, Url, Sha256;
}
