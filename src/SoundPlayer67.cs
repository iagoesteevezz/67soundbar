using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media;

namespace SixSeven
{
    /// <summary>Plays the user's sound if there is one, otherwise the built-in one.</summary>
    class SoundPlayer67
    {
        static readonly string Folder = Path.Combine(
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
            Load();
        }

        public TimeSpan Position { get { return player.Position; } }

        public bool HasCustom { get { return CustomFile() != null; } }

        static string CustomFile()
        {
            return Directory.GetFiles(Folder, "custom.*").FirstOrDefault();
        }

        void Load()
        {
            player.Open(new Uri(CustomFile() ?? ExtractDefault()));
        }

        // MediaPlayer only opens real files, not embedded resources.
        static string ExtractDefault()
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

        public void UseCustom(string source)
        {
            string pending = Path.Combine(Folder, "pending.tmp");
            File.Copy(source, pending, true); // copy first: a failure keeps the current sound
            RemoveCustom();
            File.Move(pending, Path.Combine(Folder, "custom" + Path.GetExtension(source)));
            Load();
        }

        public void UseDefault()
        {
            RemoveCustom();
            Load();
        }

        void RemoveCustom()
        {
            player.Close();
            foreach (string file in Directory.GetFiles(Folder, "custom.*")) File.Delete(file);
        }
    }
}
