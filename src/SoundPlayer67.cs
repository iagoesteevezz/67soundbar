using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;

namespace SixSeven
{
    /// <summary>Plays the built-in sound.</summary>
    class SoundPlayer67
    {
        public static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "67soundbar");

        readonly MediaPlayer player = new MediaPlayer();

        public event Action<string> Failed;

        public SoundPlayer67()
        {
            player.Volume = 1;
            player.MediaFailed += delegate(object s, ExceptionEventArgs e)
            {
                if (Failed != null) Failed(e.ErrorException.Message);
            };
            Directory.CreateDirectory(Folder);
            player.Open(new Uri(Extract()));
        }

        public TimeSpan Position { get { return player.Position; } }

        /// <summary>How loud it sounds next to the rest of the PC: 1 the same, 0.5 half as loud.</summary>
        public double Loudness
        {
            // The player scales the amplitude; about -10 dB sounds half as loud.
            set { player.Volume = Math.Pow(value, 10 / 6.02); }
        }

        // MediaPlayer only opens real files, not embedded resources.
        static string Extract()
        {
            string path = Path.Combine(Folder, "default.wav");
            using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("67.wav"))
            using (Stream file = File.Create(path))
                resource.CopyTo(file);
            return path;
        }

        public void Play()
        {
            player.Stop(); // rewinds, so it restarts if it was still playing
            player.Play();
        }
    }
}
