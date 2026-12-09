// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.IO;

static class UpdateTests
{
    const string Json = "{\"tag_name\":\"v1.1.0\",\"name\":\"Zini 1.1.0\",\"assets\":[" +
        "{\"name\":\"Zini-macOS.zip\",\"uploader\":{\"login\":\"x\"},\"digest\":\"sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"browser_download_url\":\"https://example.com/Zini-macOS.zip\"}," +
        "{\"name\":\"Zini.exe\",\"uploader\":{\"login\":\"x\"},\"digest\":\"sha256:BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB\",\"browser_download_url\":\"https://example.com/Zini.exe\"}]}";

    public static void Run(Action<string, bool, string> check)
    {
        ReleaseInfo r = UpdateCheck.ParseRelease(Json, "Zini.exe");
        check("ParseReleaseExe", r != null && r.Tag == "1.1.0" && r.Url == "https://example.com/Zini.exe" && r.Sha256 == new string('b', 64), r == null ? "null" : r.Tag + " " + r.Url + " " + r.Sha256);
        ReleaseInfo z = UpdateCheck.ParseRelease(Json, "Zini-macOS.zip");
        check("ParseReleaseZip", z != null && z.Url == "https://example.com/Zini-macOS.zip" && z.Sha256 == new string('a', 64), z == null ? "null" : z.Url);
        ReleaseInfo none = UpdateCheck.ParseRelease("{\"tag_name\":\"v1.1.0\",\"assets\":[]}", "Zini.exe");
        check("ParseReleaseWithoutAsset", none != null && none.Url == null && none.Sha256 == null, "");

        string dir = Path.Combine(Path.GetTempPath(), "zini-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string target = Path.Combine(dir, "Zini.exe"), fresh = Path.Combine(dir, "Zini.new.exe");
        File.WriteAllText(target, "old");
        File.WriteAllText(fresh, "new");
        check("Sha256Matches", UpdateCheck.Sha256Matches(fresh, "11507a0e2f5e69d5dfa40a62a1bd7b6ee57e6bcd85c67c9b8431b36fff21c437") && !UpdateCheck.Sha256Matches(fresh, new string('0', 64)), "");
        string error = UpdateCheck.Install(fresh, target);
        bool swapped = error == null && File.ReadAllText(target) == "new" && File.ReadAllText(Path.Combine(dir, UpdateCheck.OldName)) == "old";
        check("InstallSwapsFiles", swapped, error ?? "");
        UpdateCheck.RemoveOld(target);
        check("RemoveOld", !File.Exists(Path.Combine(dir, UpdateCheck.OldName)), "");
        string missing = UpdateCheck.Install(Path.Combine(dir, "nothing.exe"), target);
        check("InstallFailureKeepsOld", missing != null && File.ReadAllText(target) == "new", missing ?? "");
        Directory.Delete(dir, true);
    }
}
