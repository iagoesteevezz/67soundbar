using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("67soundbar")]
[assembly: AssemblyProduct("67soundbar")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")] // without it WPF runs in 4.0 compatibility mode

namespace SixSeven
{
    static class Program
    {
        public const string OpenedAgain = "Local\\67soundbar.opened";

        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "Local\\67soundbar", out first))
            {
                if (!first)
                {
                    // Already in the tray: let that one say so, instead of doing nothing.
                    EventWaitHandle running;
                    if (EventWaitHandle.TryOpenExisting(OpenedAgain, out running))
                        using (running) running.Set();
                    return;
                }
                Application.EnableVisualStyles();
                using (var app = new TrayApp()) Application.Run(app);
            }
        }
    }

    class TrayApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "67soundbar";
        static readonly string VolumeFile = Path.Combine(SoundPlayer67.Folder, "volume.txt");
        static readonly int[] Volumes = { 100, 75, 50, 25, 10 }; // percent of the PC volume

        readonly Control ui = new Control();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly SoundPlayer67 sound = new SoundPlayer67();
        readonly Overlay overlay;
        readonly VolumeWatcher watcher;
        readonly EventWaitHandle openedAgain = new EventWaitHandle(false, EventResetMode.AutoReset, Program.OpenedAgain);
        readonly RegisteredWaitHandle openedAgainWait;
        int soundVolume = ReadVolume();

        public TrayApp()
        {
            IntPtr handle = ui.Handle; // forces handle creation so BeginInvoke works

            sound.Failed += delegate(string message)
            {
                tray.ShowBalloonTip(5000, "67soundbar", "Couldn't play the sound: " + message, ToolTipIcon.Error);
            };
            sound.Loudness = soundVolume / 100.0;
            overlay = new Overlay(delegate { return sound.Position; }) { Level = 67 };
            overlay.WarmUp();
            watcher = new VolumeWatcher(ui);
            watcher.Changed += delegate(int level) { overlay.Level = level; };
            watcher.Reached += Play;

            tray.Icon = LoadIcon();
            tray.Text = "67soundbar";
            tray.ContextMenuStrip = BuildMenu();
            tray.Visible = true;

            openedAgainWait = ThreadPool.RegisterWaitForSingleObject(openedAgain,
                delegate { ui.BeginInvoke((Action)ShowAlreadyRunning); }, null, Timeout.Infinite, false);
        }

        void ShowAlreadyRunning()
        {
            tray.ShowBalloonTip(5000, "67soundbar is already running",
                "Right-click the 67 icon next to the clock for the options.", ToolTipIcon.Info);
        }

        void Play()
        {
            sound.Play();
            overlay.Play();
        }

        ContextMenuStrip BuildMenu()
        {
            var enabled = new ToolStripMenuItem("Enabled");
            enabled.Click += delegate { watcher.Enabled = !watcher.Enabled; };

            var startup = new ToolStripMenuItem("Start with Windows");
            startup.Click += delegate { StartsWithWindows = !StartsWithWindows; };

            var volume = new ToolStripMenuItem("Sound volume");
            foreach (int percent in Volumes)
            {
                int chosen = percent;
                var item = new ToolStripMenuItem(percent == 100 ? "Follow PC volume" : percent + "% of PC volume") { Tag = percent };
                item.Click += delegate { SetVolume(chosen); };
                volume.DropDownItems.Add(item);
                if (percent == 100) volume.DropDownItems.Add(new ToolStripSeparator());
            }

            var menu = new ContextMenuStrip();
            menu.Items.Add(enabled);
            menu.Items.Add(startup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Test", null, delegate { Play(); });
            menu.Items.Add(volume);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { ExitThread(); });

            menu.Opening += delegate
            {
                enabled.Checked = watcher.Enabled;
                startup.Checked = StartsWithWindows;
                foreach (ToolStripMenuItem item in volume.DropDownItems.OfType<ToolStripMenuItem>())
                    item.Checked = (int)item.Tag == soundVolume;
            };
            return menu;
        }

        void SetVolume(int percent)
        {
            soundVolume = percent;
            sound.Loudness = percent / 100.0;
            sound.Play(); // so it can be heard right away
            try { File.WriteAllText(VolumeFile, percent.ToString()); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                MessageBox.Show("The volume will go back to normal next time: " + e.Message, "67soundbar",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static int ReadVolume()
        {
            try
            {
                int percent;
                if (int.TryParse(File.ReadAllText(VolumeFile).Trim(), out percent) && Volumes.Contains(percent)) return percent;
            }
            catch (IOException) { } // not chosen yet
            catch (UnauthorizedAccessException) { }
            return 100;
        }

        static bool StartsWithWindows
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && RunCommand.Equals(key.GetValue(RunName) as string, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(RunName, RunCommand);
                    else key.DeleteValue(RunName, false);
                }
            }
        }

        static string RunCommand { get { return "\"" + Application.ExecutablePath + "\""; } }

        // The same icon as the .exe, at the size of the notification area.
        static Icon LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("67.ico"))
                return new Icon(stream, SystemInformation.SmallIconSize);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                using (var finished = new ManualResetEvent(false))
                    if (openedAgainWait.Unregister(finished)) finished.WaitOne();
                openedAgain.Dispose();
                watcher.Dispose();
                overlay.Close();
                tray.Visible = false;
                tray.Dispose();
                ui.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
