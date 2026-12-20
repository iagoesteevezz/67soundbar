using System;
using System.IO;
using System.Linq;

namespace SixSeven
{
    /// <summary>What the user chose in the menu: one small text file each, in the app's folder.</summary>
    static class Settings
    {
        /// <returns>The saved value, or <paramref name="standard"/> if there is none or it is not one of <paramref name="allowed"/>.</returns>
        public static int Read(string name, int[] allowed, int standard)
        {
            try
            {
                int value;
                if (int.TryParse(File.ReadAllText(PathOf(name)).Trim(), out value) && allowed.Contains(value)) return value;
            }
            catch (IOException) { } // not chosen yet
            catch (UnauthorizedAccessException) { }
            return standard;
        }

        /// <exception cref="IOException"/>
        /// <exception cref="UnauthorizedAccessException"/>
        public static void Write(string name, int value)
        {
            File.WriteAllText(PathOf(name), value.ToString());
        }

        static string PathOf(string name) { return Path.Combine(SoundPlayer67.Folder, name + ".txt"); }
    }
}
