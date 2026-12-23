using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace TheGreatSchism
{
    public partial class MainWindow : Window
    {
        enum Phase { Idle, Preparing, Playing }
        enum Tone { Info, Good, Warning, Error }

        const string SteamPlayError = "Steam's \"Play\" would fail with error 0xc000007b";

        readonly Settings settings = new Settings();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        readonly CancellationTokenSource closing = new CancellationTokenSource();

        string gameDir;
        Ue4ssState mods = Ue4ssState.NotInstalled;
        bool stagedInVortex;
        bool running;
        bool refreshing;
        Phase phase = Phase.Idle;

        public MainWindow()
        {
            InitializeComponent();
            gameDir = SteamLocator.ResolveGameDir(settings.GameDir);
            ReadState();
            ShowState();
            timer.Tick += async delegate { await RefreshAsync(); };
            Activated += async delegate { await RefreshAsync(); };
            Loaded += OnLoaded;
            Closing += OnClosing;
        }

        async void OnLoaded(object sender, RoutedEventArgs e)
        {
            timer.Start();
            PlayButton.Focus();
            if (!settings.SessionPending) return;

            if (running)
            {
                // The program was closed during a session: keep waiting for the game.
                Say(Tone.Info, "Picked up the game session that was already open. UE4SS will be turned off when it closes.");
                await FinishSessionAsync();
            }
            else if (mods == Ue4ssState.Active)
            {
                Say(Tone.Warning, "UE4SS was left on after your last session. Click \"EAC mode\" before using \"Play\" in Steam.");
            }
            else SetPending(false);
        }

        // ------------------------------------------------------------ State

        async Task RefreshAsync()
        {
            if (refreshing) return;
            refreshing = true;
            try
            {
                await Task.Run((Action)ReadState);
                ShowState();
            }
            finally { refreshing = false; }
        }

        /// <summary>Like RefreshAsync, but guarantees a read made after the call.</summary>
        async Task ReadNowAsync()
        {
            while (refreshing) await Task.Delay(20);
            await RefreshAsync();
        }

        /// <summary>Always reads the real state from disk and from the running processes.</summary>
        void ReadState()
        {
            string dir = gameDir;
            if (dir == null || !File.Exists(System.IO.Path.Combine(dir, Game.ExeName)))
                dir = SteamLocator.FindGameDir(SteamLocator.FindSteamRoot());
            Ue4ssState state = Ue4ssState.NotInstalled;
            bool staged = false;
            if (dir != null)
            {
                try { state = new Ue4ssSwitch(dir).GetState(); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (state == Ue4ssState.NotInstalled || state == Ue4ssState.BrokenLink)
                    staged = Ue4ssSwitch.IsStagedInVortex(dir);
            }
            gameDir = dir;
            mods = state;
            stagedInVortex = staged;
            running = Game.IsRunning();
        }

        void ShowState()
        {
            bool found = gameDir != null;

            Dot(GameDot, found ? "Good" : "Bad");
            GameText.Text = found ? "Game found" : "Game not found";
            PathText.Text = found ? ShortPath(gameDir) : "Click \"Choose folder\" and pick " + Game.ExeName;
            PathText.ToolTip = found ? gameDir : null;
            FolderButton.Content = found ? "Change" : "Choose folder";

            switch (mods)
            {
                case Ue4ssState.Active:
                    Dot(ModsDot, "Gold");
                    ModsText.Text = "UE4SS on";
                    break;
                case Ue4ssState.Off:
                    Dot(ModsDot, "Idle");
                    ModsText.Text = "UE4SS off";
                    break;
                case Ue4ssState.BrokenLink:
                    Dot(ModsDot, "Bad");
                    ModsText.Text = "UE4SS: the Vortex link is broken. Deploy again in Vortex.";
                    break;
                default:
                    Dot(ModsDot, "Idle");
                    ModsText.Text = !found ? "UE4SS: not checked"
                        : stagedInVortex ? "UE4SS is in Vortex but not deployed yet." : "UE4SS not installed";
                    break;
            }

            Dot(RunDot, running ? "Good" : "Idle");
            RunText.Text = running ? "Game running" : "Game closed";

            bool ready = found && !running && phase == Phase.Idle;
            PlayButton.IsEnabled = ready;
            ModsButton.IsEnabled = ready;
            EacButton.IsEnabled = ready;
            FolderButton.IsEnabled = phase == Phase.Idle;
            ModsButton.Tag = found && mods == Ue4ssState.Active ? "on" : null;
            EacButton.Tag = found && mods == Ue4ssState.Off ? "on" : null;

            if (phase == Phase.Preparing)
            {
                PlayTitle.Text = "Getting ready…";
                PlayNote.Text = "One moment";
            }
            else if (phase == Phase.Playing)
            {
                PlayTitle.Text = "Game in progress";
                PlayNote.Text = "Keep this window open or minimized";
            }
            else
            {
                PlayTitle.Text = "Play with mods";
                PlayNote.Text = running ? "Close the game first" : "Starts without EAC, turns UE4SS off on exit";
            }
            AutomationProperties.SetName(PlayButton, PlayTitle.Text);
            AutomationProperties.SetHelpText(PlayButton, PlayNote.Text);
        }

        /// <summary>The game folder without the part that is always the same.</summary>
        static string ShortPath(string dir)
        {
            string end = "\\" + Game.BinariesSubDir;
            return dir.EndsWith(end, StringComparison.OrdinalIgnoreCase) ? dir.Substring(0, dir.Length - end.Length) : dir;
        }

        void Dot(Shape dot, string brush) { dot.Fill = (Brush)FindResource(brush); }

        void Say(Tone tone, string text)
        {
            string brush = tone == Tone.Good ? "Good" : tone == Tone.Warning ? "Gold" : tone == Tone.Error ? "Bad" : "Line";
            MessagePanel.BorderBrush = (Brush)FindResource(brush);
            MessagePanel.Visibility = Visibility.Visible;
            MessageText.Text = text;
            ShowState();
            // Tell screen readers too.
            UIElementAutomationPeer.CreatePeerForElement(MessageText)
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        void SetPending(bool value)
        {
            if (settings.SessionPending == value) return;
            settings.SessionPending = value;
            settings.Save();
        }

        // ------------------------------------------------------------ Buttons

        async void OnPlayClick(object sender, RoutedEventArgs e)
        {
            if (phase != Phase.Idle) return;
            phase = Phase.Preparing;
            MessagePanel.Visibility = Visibility.Collapsed;
            Ue4ssSwitch ue4ss = null;
            try
            {
                await ReadNowAsync();
                if (gameDir == null || running || !ConfirmWithoutUe4ss())
                {
                    phase = Phase.Idle;
                    ShowState();
                    return;
                }

                Say(Tone.Info, "Making sure Steam is open and signed in…");
                if (!await GameLauncher.EnsureSteamAsync(closing.Token))
                {
                    phase = Phase.Idle;
                    Say(Tone.Error, "Couldn't open Steam. Open it, sign in and try again.");
                    return;
                }
                if (Game.IsRunning())
                {
                    phase = Phase.Idle;
                    Say(Tone.Warning, "The game is already running. Close it and try again.");
                    return;
                }

                string dir = gameDir;
                ue4ss = new Ue4ssSwitch(dir);
                SetPending(true);
                Ue4ssState result = await Task.Run((Func<Ue4ssState>)ue4ss.TurnOn);
                DateTime started = DateTime.UtcNow;
                using (Process game = await Task.Run(() => GameLauncher.Start(dir)))
                {
                    phase = Phase.Playing;
                    Say(Tone.Info, result == Ue4ssState.Active
                        ? "Game started without EAC and with UE4SS on. It will be turned off when you quit."
                        : "Game started without EAC and without UE4SS.");
                    await Task.Run((Action)game.WaitForExit);
                    if (closing.IsCancellationRequested) return;
                    int code = game.ExitCode;
                    bool tooSoon = code != 0 && DateTime.UtcNow - started < TimeSpan.FromSeconds(20);
                    bool off = await FinishSessionAsync();
                    if (tooSoon && off)
                        Say(Tone.Error, "The game closed right after starting (code 0x" + code.ToString("X8") + "). UE4SS has been turned off.");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (IsExpected(error))
            {
                phase = Phase.Idle;
                // If UE4SS got turned on, don't leave it like that.
                try
                {
                    if (ue4ss != null && !Game.IsRunning())
                    {
                        ue4ss.TurnOff();
                        SetPending(false);
                    }
                }
                catch (Exception second) when (IsExpected(second)) { }
                await ReadNowAsync();
                Fail(error);
            }
        }

        /// <summary>Without UE4SS the game can still start, but the user has to know.</summary>
        bool ConfirmWithoutUe4ss()
        {
            if (mods == Ue4ssState.Active || mods == Ue4ssState.Off) return true;
            string why = mods == Ue4ssState.BrokenLink ? "The UE4SS link is broken: deploy again in Vortex."
                : stagedInVortex ? "UE4SS is in Vortex but not deployed to the game."
                : "UE4SS is not installed in the game.";
            return MessageDialog.Ask(this, "UE4SS won't load",
                why + " The game will start without EAC, but mods that need UE4SS won't work.",
                "Cancel", "Start anyway") == DialogChoice.Other;
        }

        /// <summary>
        /// Waits for the game to close and turns UE4SS off again.
        /// Returns true if UE4SS ended up off.
        /// </summary>
        async Task<bool> FinishSessionAsync()
        {
            phase = Phase.Playing;
            ShowState();
            try { await GameLauncher.WaitUntilClosedAsync(closing.Token); }
            catch (OperationCanceledException) { return false; }

            string reason = "";
            bool active = true;
            var ue4ss = new Ue4ssSwitch(gameDir);
            for (int attempt = 0; attempt < 10 && active; attempt++)
            {
                if (attempt > 0) await Task.Delay(1000);
                try
                {
                    ue4ss.TurnOff();
                    active = ue4ss.HasActiveEntry();
                    reason = "";
                }
                catch (Exception e) when (IsExpected(e)) { reason = " (" + e.Message + ")"; }
            }
            phase = Phase.Idle;
            if (!active) SetPending(false);
            await ReadNowAsync();
            if (active)
                Say(Tone.Error, "Couldn't turn UE4SS off. Click \"EAC mode\" before using \"Play\" in Steam, or you'll get error 0xc000007b." + reason);
            else
                Say(Tone.Good, "Session finished. UE4SS is not active: you can use \"Play\" in Steam.");
            return !active;
        }

        async void OnModsClick(object sender, RoutedEventArgs e) { await SwitchAsync(true); }
        async void OnEacClick(object sender, RoutedEventArgs e) { await SwitchAsync(false); }

        async Task SwitchAsync(bool on)
        {
            if (phase != Phase.Idle) return;
            phase = Phase.Preparing;
            try
            {
                await ReadNowAsync();
                if (gameDir == null || running)
                {
                    phase = Phase.Idle;
                    ShowState();
                    return;
                }
                var ue4ss = new Ue4ssSwitch(gameDir);
                Ue4ssState result = on ? ue4ss.TurnOn() : ue4ss.TurnOff();
                SetPending(false);
                await ReadNowAsync();
                phase = Phase.Idle;
                if (!on)
                    Say(Tone.Good, "EAC mode: UE4SS is not active. You can use \"Play\" in Steam. Your .pak mods are left as they are.");
                else if (result == Ue4ssState.Active)
                    Say(Tone.Good, "Mods mode: UE4SS is on. Start with \"Play with mods\"; " + SteamPlayError + ".");
                else if (result == Ue4ssState.BrokenLink)
                    Say(Tone.Error, "The UE4SS link is broken. Open Vortex and deploy your mods again.");
                else if (stagedInVortex)
                    Say(Tone.Warning, "UE4SS is in Vortex but not in the game. Open Vortex and deploy your mods.");
                else
                    Say(Tone.Warning, "UE4SS is not installed. Install it first (with Vortex or by hand) and try again.");
            }
            catch (Exception error) when (IsExpected(error))
            {
                phase = Phase.Idle;
                await ReadNowAsync();
                Fail(error);
            }
        }

        static bool IsExpected(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException || e is Win32Exception || e is InvalidOperationException;
        }

        void Fail(Exception error) { Say(Tone.Error, "Couldn't finish: " + error.Message); }

        async void OnFolderClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Choose " + Game.ExeName + "  (" + Game.BinariesSubDir + ")",
                Filter = Game.ExeName + "|" + Game.ExeName,
                CheckFileExists = true
            };
            if (gameDir != null) dialog.InitialDirectory = gameDir;
            if (dialog.ShowDialog(this) != true) return;

            string dir = SteamLocator.ResolveGameDir(dialog.FileName);
            if (dir == null)
            {
                Say(Tone.Error, "That file is not the game.");
                return;
            }
            while (refreshing) await Task.Delay(20);
            gameDir = dir;
            settings.GameDir = dir;
            settings.Save();
            await RefreshAsync();
            Say(Tone.Good, "Folder saved.");
        }

        // ------------------------------------------------------------ Window

        public void BringToFront()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        void OnMinimizeClick(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        void OnCloseClick(object sender, RoutedEventArgs e) { Close(); }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (phase == Phase.Playing && mods == Ue4ssState.Active && !App.WindowsIsClosing)
            {
                DialogChoice choice = MessageDialog.Ask(this, "The game is still running",
                    "If you close now, UE4SS stays on and " + SteamPlayError
                        + " until you open this program again and click \"EAC mode\".",
                    "Minimize and keep going", "Close anyway");
                if (choice != DialogChoice.Other)
                {
                    e.Cancel = true;
                    // After the close is cancelled; inside this event it has no effect.
                    if (choice == DialogChoice.Main)
                        Dispatcher.BeginInvoke(new Action(() => WindowState = WindowState.Minimized));
                    return;
                }
            }
            timer.Stop();
            closing.Cancel();
        }
    }
}
