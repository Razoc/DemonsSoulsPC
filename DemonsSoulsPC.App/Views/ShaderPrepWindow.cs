using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DemonsSoulsPC.App.Services;

namespace DemonsSoulsPC.App.Views
{
    // Shown by Play while the shaders were never precompiled for this engine and graphics driver
    // (GameSetup.PrecompileNeeded): the full precompile with a progress bar, then the game. It is mandatory: there is no
    // way to play before every shader and pipeline is compiled (0.2.0's "Play now" and quick run left players with
    // freezes of up to 18 s). Closing the window stops it (what is done is kept, the next Play continues) and starts
    // nothing; a failure offers to try again, never the game.
    public class ShaderPrepWindow : Window
    {
        public enum Outcome { Done, Closed }

        private readonly string _root;
        private readonly string _dump;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly ProgressBar _bar;
        private readonly TextBlock _status;
        private readonly TextBlock _remaining;
        private readonly Stopwatch _clock = new Stopwatch();
        private int _firstPercent = -1;
        private TimeSpan _firstAt;
        private Outcome _outcome = Outcome.Closed;
        private bool _finished;

        private ShaderPrepWindow(string root, string dump, bool thenPlay)
        {
            _root = root;
            _dump = dump;
            Title = Loc.T("Prep.Title");
            Width = 620;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (TryFindResource("MainWindowStyle") is Style windowStyle) Style = windowStyle;
            try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Resources/dspc.ico")); } catch { }

            var panel = new StackPanel { Margin = new Thickness(32) };
            // After a graphics driver update: why it is back (the driver's compiled shaders are its own: a new one
            // throws them all away, as in every PC game).
            var driver = GameSetup.DriverChange(root);
            panel.Children.Add(Text(driver == null ? Loc.T("Prep.Heading") : Loc.T("Prep.DriverHeading"), "TitleTextStyle", new Thickness(0, 0, 0, 12)));
            panel.Children.Add(Text(!thenPlay ? Loc.T("Prep.RebuildIntro")
                : driver == null ? Loc.T("Prep.Intro") : string.Format(Loc.T("Prep.DriverIntro"), driver.Value.Old, driver.Value.New),
                "BodyTextStyle", new Thickness(0, 0, 0, 20)));
            _bar = new ProgressBar { Height = 14, Minimum = 0, Maximum = 100, IsIndeterminate = true };
            if (TryFindResource("ModernProgressBarStyle") is Style barStyle) _bar.Style = barStyle;
            panel.Children.Add(_bar);
            _status = Text(Loc.T("Prep.Starting"), "BodyTextStyle", new Thickness(0, 12, 0, 0));
            panel.Children.Add(_status);
            _remaining = Text("", "MutedTextStyle", new Thickness(0, 4, 0, 0));
            panel.Children.Add(_remaining);
            panel.Children.Add(Text(Loc.T("Prep.CloseHint"), "MutedTextStyle", new Thickness(0, 20, 0, 0)));
            Content = panel;

            Loaded += async (s, e) => await RunAsync();
            Closing += (s, e) => { if (!_finished) _stop.Cancel(); };
        }

        private TextBlock Text(string text, string style, Thickness margin)
        {
            var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = margin };
            if (TryFindResource(style) is Style found) block.Style = found;
            return block;
        }

        private async Task RunAsync()
        {
            _clock.Start();
            var progress = new Progress<(int Percent, string Message)>(Report);
            while (true)
            {
                int code;
                string error = "";
                try { code = await GameSetup.PrecompileAsync(_root, _dump, progress, _stop.Token); }
                catch (Exception ex)
                {
                    GameSetup.AppendLog(System.IO.Path.Combine(_root, "Logs", "precompile.log"), "launcher: " + ex + Environment.NewLine);
                    code = -1;
                    error = "\n" + ex.Message; // the log may be the very file that could not be opened
                }
                if (_stop.IsCancellationRequested) break; // the window was closed: no game
                if (code == 0) { _outcome = Outcome.Done; break; }
                if (code == GameSetup.AlreadyRunning)
                {
                    MessageBox.Show(this, Loc.T("Prep.AlreadyRunning"), "Demon’s Souls PC", MessageBoxButton.OK, MessageBoxImage.Information);
                    break;
                }
                // A failure never starts the game: try again (it resumes where it stopped) or close.
                var retry = MessageBox.Show(this, string.Format(Loc.T("Precompile failed (code {0}): see Logs\\precompile.log."), code) + error + "\n\n" + Loc.T("Prep.FailedRetry"),
                    "Demon’s Souls PC", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
                if (retry != MessageBoxResult.Yes) break;
                _bar.IsIndeterminate = true;
                _status.Text = Loc.T("Prep.Starting");
                _remaining.Text = "";
                _firstPercent = -1;
            }
            _finished = true;
            Close();
        }

        private void Report((int Percent, string Message) p)
        {
            _status.Text = p.Message;
            if (p.Percent < 0) return;
            _bar.IsIndeterminate = false;
            _bar.Value = p.Percent;
            Title = $"{p.Percent} % · {Loc.T("Prep.Title")}";
            // The time left from the pace since the first progress line (the planning before it does not count).
            if (_firstPercent < 0) { _firstPercent = p.Percent; _firstAt = _clock.Elapsed; return; }
            var done = p.Percent - _firstPercent;
            if (done <= 0 || p.Percent >= 100) return;
            var minutes = (_clock.Elapsed - _firstAt).TotalMinutes / done * (100 - p.Percent);
            _remaining.Text = minutes < 1.5 ? Loc.T("Prep.LeftAlmost") : string.Format(Loc.T("Prep.LeftMinutes"), (int)Math.Ceiling(minutes));
        }

        // Before Play: prepares the shaders when needed. False: the window was closed (the game is not started).
        public static bool PrepareBeforePlay(string root, string? dump, Window? owner = null)
        {
            if (!GameSetup.IsGame(dump)) return true;
            if (!GameSetup.PrecompileNeeded(root)) return true;
            // Said before the long preparation, not after it (issues #7, #9, #15, #30: all GTX 10 series).
            string? card = null;
            try { card = new HardwareDetector().DetectHardware().SelectedGpu?.Name; } catch { }
            if (EngineError.IsOldNvidiaCard(card) &&
                MessageBox.Show(Loc.T("Gpu.Unsupported", card!), "Demon’s Souls PC", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                return false;
            var window = new ShaderPrepWindow(root, dump!, thenPlay: true);
            if (owner != null && owner.IsVisible) window.Owner = owner;
            window.ShowDialog();
            return window._outcome != Outcome.Closed;
        }

        // The launcher's "Precompile the shaders" button (0.2.5): the same window on its own, whatever is done already
        // (the run keeps what is there and completes the rest); nothing starts after it.
        public static void PrepareNow(string root, string dump) => new ShaderPrepWindow(root, dump, thenPlay: false).ShowDialog();
    }
}
