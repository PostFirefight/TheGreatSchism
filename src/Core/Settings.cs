using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TheGreatSchism
{
    /// <summary>
    /// Settings in %LOCALAPPDATA%\TheGreatSchism\settings.ini (plain text).
    /// This is the only thing the program writes outside the game folder.
    /// </summary>
    sealed class Settings
    {
#if E2E
        const string Folder = "TheGreatSchism-E2E";
#else
        const string Folder = "TheGreatSchism";
#endif
        readonly string file;

        /// <summary>Folder picked by hand; empty = find it through Steam.</summary>
        public string GameDir = "";
        /// <summary>UE4SS was turned on for a session and hasn't been turned off yet.</summary>
        public bool SessionPending;

        public Settings() : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder, "settings.ini")) { }

        public Settings(string path)
        {
            file = path;
            try
            {
                if (!File.Exists(file)) return;
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 1) continue;
                    string value = line.Substring(eq + 1).Trim();
                    switch (line.Substring(0, eq).Trim())
                    {
                        case "game_dir": GameDir = value; break;
                        case "session_pending": SessionPending = value == "1"; break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, new List<string>
                {
                    "game_dir=" + GameDir,
                    "session_pending=" + (SessionPending ? "1" : "0")
                }, new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
