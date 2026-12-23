using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TheGreatSchism
{
    /// <summary>Opens Steam if needed, starts the game and waits for it to close.</summary>
    static class GameLauncher
    {
        /// <summary>
        /// Makes sure Steam is open and signed in. Returns false if Steam can't be
        /// found or doesn't open.
        /// </summary>
        public static async Task<bool> EnsureSteamAsync(CancellationToken cancel)
        {
#if E2E
            await Task.Delay(300, cancel);
            return true;
#else
            bool wasOpen = Game.IsProcessRunning("steam");
            if (!wasOpen)
            {
                string exe = SteamLocator.FindSteamExe();
                if (exe == null) return false;
                using (Process.Start(new ProcessStartInfo(exe, "-silent") { UseShellExecute = true })) { }
            }
            // One minute at most: if Steam never reports a signed-in user, go on anyway.
            for (int i = 0; i < 60; i++)
            {
                if (Game.IsProcessRunning("steam") && SteamLocator.IsSignedIn())
                {
                    // Just opened: give it a moment to finish loading.
                    if (!wasOpen) await Task.Delay(5000, cancel);
                    return true;
                }
                await Task.Delay(1000, cancel);
            }
            return Game.IsProcessRunning("steam");
#endif
        }

        public static Process Start(string gameDir)
        {
            var info = new ProcessStartInfo(Path.Combine(gameDir, Game.ExeName), Game.Arguments)
            {
                WorkingDirectory = gameDir,
                UseShellExecute = false
            };
            // Lets Steam recognise the game without restarting it with EAC.
            info.EnvironmentVariables["SteamAppId"] = Game.SteamAppId;
            info.EnvironmentVariables["SteamGameId"] = Game.SteamAppId;
            return Process.Start(info);
        }

        /// <summary>Returns once no game process has been running for 3 seconds.</summary>
        public static async Task WaitUntilClosedAsync(CancellationToken cancel)
        {
            for (int quiet = 0; quiet < 3; )
            {
                await Task.Delay(1000, cancel);
                quiet = Game.IsRunning() ? 0 : quiet + 1;
            }
        }
    }
}
