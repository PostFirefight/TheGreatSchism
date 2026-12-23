using System.Diagnostics;

namespace TheGreatSchism
{
    /// <summary>Fixed facts about the game.</summary>
    static class Game
    {
        public const string SteamAppId = "2806050";
        public const string DefaultInstallDir = "Halo Campaign Evolved";
        public const string BinariesSubDir = @"Meteorite\Binaries\Win64";

        /// <summary>The game's own switch: starts it without Easy Anti-Cheat.</summary>
        public const string Arguments = "-noeac";

#if E2E
        public const string ProcessName = "SchismFakeGame";
#else
        public const string ProcessName = "HaloCampaignEvolved";
#endif
        public const string ExeName = ProcessName + ".exe";

        public static bool IsRunning() { return IsProcessRunning(ProcessName); }

        public static bool IsProcessRunning(string name)
        {
            Process[] found = Process.GetProcessesByName(name);
            foreach (Process p in found) p.Dispose();
            return found.Length > 0;
        }
    }
}
