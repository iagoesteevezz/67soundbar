using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace SixSeven
{
    /// <summary>Look-alike of the Windows 11 volume flyout, measured from a screenshot.</summary>
    class VolumeBar : Canvas
    {
        public const double BarWidth = 192, BarHeight = 48;

        /// <summary>From the top of the bar to the bottom of the work area.</summary>
        public const double FlyoutHeight = 61.6;

        const double TrackLeft = 41.6, TrackWidth = 110.4;

        const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const string Accent = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";

        readonly Border body = new Border { Width = BarWidth + 1.6, Height = BarHeight + .8, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(.8) };
        readonly TextBlock icon = new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16 };
        readonly TextBlock number = new TextBlock { FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 14, Width = 40, TextAlignment = TextAlignment.Center };
        readonly Rectangle track = new Rectangle { Width = TrackWidth, Height = 4, RadiusX = 2, RadiusY = 2 };
        readonly Rectangle fill = new Rectangle { Height = 4, RadiusX = 2, RadiusY = 2 };

        public VolumeBar()
        {
            Width = BarWidth;
            Height = BarHeight;
            Add(body, -.8, 0); // the border is drawn outside
            Add(icon, 12.4, 16);
            Add(track, TrackLeft, 22);
            Add(fill, TrackLeft, 22);
            Add(number, 151.6, 14.5);
            ApplyTheme();
        }

        void Add(UIElement element, double left, double top)
        {
            SetLeft(element, left);
            SetTop(element, top);
            Children.Add(element);
        }

        public int Level
        {
            set
            {
                number.Text = value.ToString();
                fill.Width = TrackWidth * value / 100;
                icon.Text = value == 0 ? "\uE992" : value < 33 ? "\uE993" : value < 66 ? "\uE994" : "\uE995";
            }
        }

        public void ApplyTheme()
        {
            bool light = Equals(Registry.GetValue(Personalize, "SystemUsesLightTheme", 0), 1);
            body.Background = Solid(light ? Color.FromRgb(242, 242, 244) : Color.FromRgb(42, 45, 56));
            body.BorderBrush = Solid(light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(70, 0, 0, 0));
            icon.Foreground = number.Foreground = Solid(light ? Color.FromRgb(27, 27, 27) : Colors.White);
            track.Fill = Solid(light ? Color.FromRgb(138, 138, 138) : Color.FromRgb(158, 159, 165));

            // Eight RGBA shades, from lightest to darkest; Windows uses the 2nd on dark and the 5th on light.
            var palette = Registry.GetValue(Accent, "AccentPalette", null) as byte[];
            int shade = (light ? 4 : 1) * 4;
            fill.Fill = Solid(palette != null && palette.Length >= 32
                ? Color.FromRgb(palette[shade], palette[shade + 1], palette[shade + 2])
                : light ? Color.FromRgb(0, 103, 192) : Color.FromRgb(76, 194, 255));
        }

        static Brush Solid(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
