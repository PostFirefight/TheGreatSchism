using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace TheGreatSchism
{
    enum Ue4ssState
    {
        /// <summary>Neither dwmapi.dll nor dwmapi.dll.mods-off is there.</summary>
        NotInstalled,
        /// <summary>dwmapi.dll is in place: UE4SS loads with the game.</summary>
        Active,
        /// <summary>Only dwmapi.dll.mods-off is there: the game starts clean.</summary>
        Off,
        /// <summary>The Vortex link exists, but the file it points to doesn't.</summary>
        BrokenLink
    }

    /// <summary>
    /// Turns UE4SS on and off by renaming a single file:
    ///     dwmapi.dll  &lt;-&gt;  dwmapi.dll.mods-off
    /// If the file is a Vortex link, the link is renamed; the file it points to is
    /// never touched.
    /// </summary>
    sealed class Ue4ssSwitch
    {
        public const string OnName = "dwmapi.dll";
        public const string OffName = "dwmapi.dll.mods-off";

        enum Entry { Missing, Ok, Broken }

        readonly string dir;
        readonly string on;
        readonly string off;

        public Ue4ssSwitch(string gameDir)
        {
            dir = gameDir;
            on = Path.Combine(dir, OnName);
            off = Path.Combine(dir, OffName);
        }

        public Ue4ssState GetState()
        {
            Entry a = Look(on), b = Look(off);
            if (a == Entry.Ok) return Ue4ssState.Active;
            if (b == Entry.Ok) return Ue4ssState.Off;
            if (a == Entry.Broken || b == Entry.Broken) return Ue4ssState.BrokenLink;
            return Ue4ssState.NotInstalled;
        }

        /// <summary>There is a dwmapi.dll entry, even a broken link.</summary>
        public bool HasActiveEntry() { return Look(on) != Entry.Missing; }

        /// <summary>Leaves UE4SS on. Returns the resulting state.</summary>
        public Ue4ssState TurnOn()
        {
            Ue4ssState state = GetState();
            if (state != Ue4ssState.Off) return state;
            // A broken link may still be holding the dwmapi.dll name.
            Swap(off, on, IsLink);
            return GetState();
        }

        /// <summary>Leaves UE4SS off. Returns the resulting state.</summary>
        public Ue4ssState TurnOff()
        {
            Entry a = Look(on), b = Look(off);
            if (a == Entry.Missing) return GetState();

            if (a == Entry.Broken && b == Entry.Ok)
            {
                // The good copy is already off: only the broken link is left over.
                if (IsLink(on)) File.Delete(on);
                return GetState();
            }
            // Vortex may have deployed dwmapi.dll again while UE4SS was off. The old copy
            // is only deleted if it is a link or identical; otherwise it is kept.
            Swap(on, off, old => IsLink(old) || SameContent(old, off));
            return GetState();
        }

        /// <summary>
        /// Renames <paramref name="from"/> to <paramref name="to"/>. If the name is taken,
        /// the current entry is moved aside first and put back if anything fails.
        /// </summary>
        void Swap(string from, string to, Func<string, bool> canDiscard)
        {
            string aside = null;
            if (Look(to) != Entry.Missing)
            {
                aside = FreeName(Path.Combine(dir, OffName + ".bak"));
                File.Move(to, aside);
            }
            try
            {
                File.Move(from, to);
            }
            catch
            {
                if (aside != null) File.Move(aside, to);
                throw;
            }
            if (aside != null && canDiscard(aside)) File.Delete(aside);
        }

        string FreeName(string wanted)
        {
            string name = wanted;
            for (int i = 2; Look(name) != Entry.Missing; i++) name = wanted + i;
            return name;
        }

        /// <summary>
        /// Looks at the directory entry, not just File.Exists, which can report "missing"
        /// for a link whose target is gone.
        /// </summary>
        Entry Look(string path)
        {
            if (Find(path) == null) return Entry.Missing;
            try
            {
                using (OpenRead(path)) return Entry.Ok;
            }
            catch (FileNotFoundException) { return Entry.Broken; }
            catch (DirectoryNotFoundException) { return Entry.Broken; }
            catch (UnauthorizedAccessException) { return Entry.Ok; }
            catch (IOException e)
            {
                bool inUse = (e.HResult & 0xFFFF) == 32 || (e.HResult & 0xFFFF) == 33;
                return !inUse && IsLink(path) ? Entry.Broken : Entry.Ok;
            }
        }

        FileInfo Find(string path)
        {
            string name = Path.GetFileName(path);
            if (!Directory.Exists(dir)) return null;
            foreach (FileInfo f in new DirectoryInfo(dir).GetFiles(name))
                if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        bool IsLink(string path)
        {
            FileInfo f = Find(path);
            return f != null && (f.Attributes & FileAttributes.ReparsePoint) != 0;
        }

        static FileStream OpenRead(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        static bool SameContent(string a, string b)
        {
            try
            {
                using (var x = new BufferedStream(OpenRead(a), 65536))
                using (var y = new BufferedStream(OpenRead(b), 65536))
                {
                    if (x.Length != y.Length) return false;
                    int c;
                    while ((c = x.ReadByte()) == y.ReadByte()) if (c < 0) return true;
                    return false;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>
        /// Looks for UE4SS in the Vortex mods folder, to say "not deployed" instead of
        /// "not installed". Read only.
        /// </summary>
        public static bool IsStagedInVortex(string gameDir)
        {
            foreach (string staging in VortexStagingDirs(gameDir))
            {
                try
                {
                    if (!Directory.Exists(staging)) continue;
                    foreach (string mod in Directory.GetDirectories(staging))
                        if (File.Exists(Path.Combine(mod, OnName))
                            || File.Exists(Path.Combine(mod, Game.BinariesSubDir, OnName)))
                            return true;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
            }
            return false;
        }

        static IEnumerable<string> VortexStagingDirs(string gameDir)
        {
            var dirs = new List<string>();
            try
            {
                // Vortex writes its mods folder into these files.
                foreach (string json in Directory.GetFiles(gameDir, "vortex.deployment*.json"))
                {
                    Match m = Regex.Match(File.ReadAllText(json), "\"stagingPath\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                    if (m.Success) dirs.Add(Regex.Unescape(m.Groups[1].Value));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Vortex\halocampaignevolved\mods"));
            return dirs;
        }
    }
}
