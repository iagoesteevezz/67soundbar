using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;

[assembly: AssemblyTitle("67soundbar")]
[assembly: AssemblyProduct("67soundbar")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")] // without it WPF runs in 4.0 compatibility mode

namespace SixSeven
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "Local\\67soundbar", out first))
            {
                if (!first) return; // already in the tray
                Application.EnableVisualStyles();
                using (var app = new TrayApp()) Application.Run(app);
            }
        }
    }

    class TrayApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "67soundbar";

        readonly Control ui = new Control();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly SoundPlayer67 sound = new SoundPlayer67();
        readonly Overlay overlay;
        readonly VolumeWatcher watcher;

        public TrayApp()
        {
            IntPtr handle = ui.Handle; // forces handle creation so BeginInvoke works

            sound.Failed += delegate(string message)
            {
                tray.ShowBalloonTip(5000, "67soundbar", "No se pudo reproducir el sonido: " + message, ToolTipIcon.Error);
            };
            overlay = new Overlay(delegate { return sound.Position; }) { Level = 67 };
            overlay.WarmUp();
            watcher = new VolumeWatcher(ui);
            watcher.Changed += delegate(int level) { overlay.Level = level; };
            watcher.Reached += Play;

            tray.Icon = DrawIcon();
            tray.Text = "67soundbar";
            tray.ContextMenuStrip = BuildMenu();
            tray.Visible = true;
        }

        void Play()
        {
            sound.Play();
            overlay.Play();
        }

        ContextMenuStrip BuildMenu()
        {
            var enabled = new ToolStripMenuItem("Activado");
            enabled.Click += delegate { watcher.Enabled = !watcher.Enabled; };

            var startup = new ToolStripMenuItem("Iniciar con Windows");
            startup.Click += delegate { StartsWithWindows = !StartsWithWindows; };

            var restore = new ToolStripMenuItem("Usar sonido original");
            restore.Click += delegate { TryFile(sound.UseDefault); };

            var menu = new ContextMenuStrip();
            menu.Items.Add(enabled);
            menu.Items.Add(startup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Probar", null, delegate { Play(); });
            menu.Items.Add("Cambiar sonido...", null, delegate { ChooseSound(); });
            menu.Items.Add(restore);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Salir", null, delegate { ExitThread(); });

            menu.Opening += delegate
            {
                enabled.Checked = watcher.Enabled;
                startup.Checked = StartsWithWindows;
                restore.Enabled = sound.HasCustom;
            };
            return menu;
        }

        void ChooseSound()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Elige el sonido del 67";
                dialog.Filter = "Audio|*.mp3;*.wav;*.m4a;*.wma";
                if (dialog.ShowDialog() != DialogResult.OK) return;
                TryFile(delegate { sound.UseCustom(dialog.FileName); Play(); });
            }
        }

        static void TryFile(Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                MessageBox.Show(e.Message, "67soundbar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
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

        static Icon DrawIcon()
        {
            using (var bitmap = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bitmap))
            using (var font = new Font("Arial Black", 20, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var format = new StringFormat())
            {
                format.Alignment = format.LineAlignment = StringAlignment.Center;
                format.FormatFlags = StringFormatFlags.NoWrap;
                g.Clear(Color.FromArgb(120, 20, 200));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString("67", font, Brushes.White, new RectangleF(-8, 0, 48, 33), format);
                return Icon.FromHandle(bitmap.GetHicon());
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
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
