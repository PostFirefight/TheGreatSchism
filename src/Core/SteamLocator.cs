using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TheGreatSchism
{
    /// <summary>Finds Steam and the game folder. Read only.</summary>
    static class SteamLocator
    {
        const string UserKey = @"HKEY_CURRENT_USER\Software\Valve\Steam";
        const string MachineKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam";

        public static string FindSteamRoot()
        {
#if E2E
            return Environment.GetEnvironmentVariable("TGS_TEST_STEAM");
#else
            foreach (string value in new[]
            {
                Registry.GetValue(UserKey, "SteamPath", null) as string,
                Registry.GetValue(MachineKey, "InstallPath", null) as string
            })
            {
                if (string.IsNullOrWhiteSpace(value)) continue;
                try
                {
                    string full = Path.GetFullPath(value);
                    if (Directory.Exists(full)) return full;
                }
                catch (Exception e) when (IsPathProblem(e)) { }
            }
            return null;
#endif
        }

        public static string FindSteamExe()
        {
            string root = FindSteamRoot();
            if (root == null) return null;
            string exe = Path.Combine(root, "steam.exe");
            return File.Exists(exe) ? exe : null;
        }

        /// <summary>A user is signed in to Steam (not just the process running).</summary>
        public static bool IsSignedIn()
        {
            object user = Registry.GetValue(UserKey + @"\ActiveProcess", "ActiveUser", null);
            return user is int id && id != 0;
        }

        /// <summary>The game's Win64 folder, or null if it isn't found.</summary>
        public static string FindGameDir(string steamRoot)
        {
            if (string.IsNullOrEmpty(steamRoot)) return null;
            foreach (string library in Libraries(steamRoot))
            {
                try
                {
                    string manifest = Path.Combine(library, "steamapps", "appmanifest_" + Game.SteamAppId + ".acf");
                    if (!File.Exists(manifest)) continue;
                    string name = null;
                    foreach (string v in Values(ReadShared(manifest), "installdir")) { name = v; break; }
                    if (string.IsNullOrWhiteSpace(name)) name = Game.DefaultInstallDir;
                    string dir = ResolveGameDir(Path.Combine(library, "steamapps", "common", name));
                    if (dir != null) return dir;
                }
                catch (Exception e) when (IsPathProblem(e)) { }
            }
            return null;
        }

        public static List<string> Libraries(string steamRoot)
        {
            var list = new List<string> { steamRoot };
            try
            {
                string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (string path in Values(ReadShared(vdf), "path"))
                        if (!list.Exists(x => string.Equals(x.TrimEnd('\\', '/'), path.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)))
                            list.Add(path);
            }
            catch (Exception e) when (IsPathProblem(e)) { }
            return list;
        }

        /// <summary>
        /// Accepts the game folder, any of its parent folders inside the game, or the
        /// .exe itself, and returns the Win64 folder (null if it isn't the game).
        /// </summary>
        public static string ResolveGameDir(string picked)
        {
            if (string.IsNullOrWhiteSpace(picked)) return null;
            try
            {
                string dir = Path.GetFullPath(picked.Trim().Trim('"'));
                if (File.Exists(dir)) dir = Path.GetDirectoryName(dir);
                foreach (string sub in new[] { "", @"Binaries\Win64", Game.BinariesSubDir })
                {
                    string candidate = Path.Combine(dir, sub);
                    if (File.Exists(Path.Combine(candidate, Game.ExeName))) return candidate.TrimEnd('\\');
                }
            }
            catch (Exception e) when (IsPathProblem(e)) { }
            return null;
        }

        /// <summary>Reads the  "key"  "value"  pairs of a Steam VDF/ACF file.</summary>
        static IEnumerable<string> Values(string text, string key)
        {
            foreach (Match m in Regex.Matches(text, "\"" + Regex.Escape(key) + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase))
                yield return Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1");
        }

        static string ReadShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        static bool IsPathProblem(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException || e is ArgumentException
                || e is NotSupportedException || e is System.Security.SecurityException;
        }
    }
}
