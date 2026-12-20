using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SixSeven
{
    /// <summary>Where the characters stand: on the volume bar, or on the taskbar at one side of it.</summary>
    enum Placement { Above, Left, Right }

    /// <summary>
    /// Click-through window with the characters standing on the volume bar.
    ///
    /// Windows draws its own bar above every normal window, so the characters come out
    /// from behind it. That bar leaves after about 2 s, sooner than the song ends, so an
    /// identical <see cref="VolumeBar"/> waits right underneath and takes over.
    /// </summary>
    class Overlay : Window
    {
        // ---- Timing, in seconds of the song (and of the video the sprites come from) ----
        const double Fps = 30;
        public const double Beat = 2 / 3.0;  // 90 BPM
        const double DropTime = 1.55;
        const double SpinStart = 1.1;        // the kid spins alone until the drop...
        const double SpinEnd = DropTime + .1; // ...and the monster only finishes the last quarter turn
        const double WaveGrowth = .2;        // the wave bursts out at the drop, together with the monster
        const double ExitStart = 3.7;
        const double End = 3.98;

        // ---- Sprites ----
        const int KidFrames = 44;
        const int MonsterFirst = 54, MonsterLast = 108; // video frames
        const double SpriteSize = 303;       // the video is 256 wide, plus margins
        const double SpriteFeet = 260;       // row of the sprite that rests on the bar

        // ---- Layout ----
        const double StageWidth = 520, StageHeight = 440; // StageHeight is also the ground they stand on
        const double Behind = 8;             // how far the characters reach down behind the bar
        const double Apart = 150;            // beside the bar: from its edge to the middle of the characters

        readonly Func<TimeSpan> songPosition;
        readonly VolumeBar bar = new VolumeBar();
        readonly BlackWave wave = new BlackWave(StageWidth, StageHeight);
        readonly Canvas stage = new Canvas();
        readonly Canvas characters = new Canvas(); // the stage and the wave, scaled together; the bar keeps its size
        readonly ScaleTransform zoom = new ScaleTransform(1, 1, StageWidth / 2, StageHeight);
        readonly Image sprite = new Image();
        Geometry kidArea;                    // where the kid may show
        readonly ScaleTransform scale = new ScaleTransform();
        readonly RotateTransform tilt = new RotateTransform();
        readonly TranslateTransform move = new TranslateTransform();

        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        static readonly TimeSpan ShortestPicture = TimeSpan.FromMilliseconds(9);
        TimeSpan lastPosition, lastPicture;
        double songOffset;                   // song time - clock time
        bool songStarted, running;
        string currentSprite;

        /// <param name="songPosition">Playback position, used to stay in sync with the music.</param>
        public Overlay(Func<TimeSpan> songPosition)
        {
            this.songPosition = songPosition;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = null;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            IsHitTestVisible = false;
            Title = "67soundbar";
            CharacterSize = 1;
            Content = BuildStage();
        }

        /// <summary>Size of the characters and their smoke, 1 is normal. Used from the next <see cref="Play"/>.</summary>
        public double CharacterSize { get; set; }

        /// <summary>Used from the next <see cref="Play"/>.</summary>
        public Placement Placement { get; set; }

        UIElement BuildStage()
        {
            var transform = new TransformGroup();
            transform.Children.Add(scale);
            transform.Children.Add(tilt);
            transform.Children.Add(move);
            sprite.Width = sprite.Height = SpriteSize;
            sprite.RenderTransform = transform;
            sprite.RenderTransformOrigin = new Point(.5, SpriteFeet / SpriteSize);
            RenderOptions.SetBitmapScalingMode(sprite, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(sprite, (StageWidth - SpriteSize) / 2);
            Canvas.SetTop(sprite, StageHeight - SpriteFeet);
            stage.Children.Add(sprite);

            Canvas.SetLeft(wave, StageWidth / 2);
            Canvas.SetTop(wave, StageHeight);

            characters.Children.Add(wave);
            characters.Children.Add(stage);
            characters.RenderTransform = zoom;

            var root = new Canvas();
            root.Children.Add(characters);
            root.Children.Add(bar);
            return root;
        }

        /// <summary>Sizes the window around the bar and the characters.</summary>
        /// <param name="barTop">Middle of the top of the bar, in WPF units.</param>
        void Layout(Point barTop)
        {
            double factor = CharacterSize;
            Point feet = barTop;
            if (Placement != Placement.Above)
            {
                // Beside the bar they stand on the taskbar, which is at the bottom of the work area.
                double away = VolumeBar.BarWidth / 2 + Apart * factor;
                feet = new Point(barTop.X + (Placement == Placement.Left ? -away : away), barTop.Y + VolumeBar.FlyoutHeight);
            }

            var barArea = new Rect(barTop.X - VolumeBar.BarWidth / 2 - 1, barTop.Y, VolumeBar.BarWidth + 2, VolumeBar.BarHeight + 2);
            var area = new Rect(feet.X - StageWidth / 2 * factor, feet.Y - StageHeight * factor, StageWidth * factor, StageHeight * factor);
            area.Union(barArea);
            Left = area.Left;
            Top = area.Top;
            if (Width != area.Width) Width = area.Width;
            if (Height != area.Height) Height = area.Height;

            Canvas.SetLeft(bar, barTop.X - VolumeBar.BarWidth / 2 - area.Left);
            Canvas.SetTop(bar, barTop.Y - area.Top);
            Canvas.SetLeft(characters, feet.X - StageWidth / 2 - area.Left);
            Canvas.SetTop(characters, feet.Y - StageHeight - area.Top);
            zoom.ScaleX = zoom.ScaleY = factor;
            kidArea = Placement == Placement.Above ? AboveBar(factor) : new RectangleGeometry(new Rect(0, 0, StageWidth, StageHeight));
        }

        /// <summary>
        /// Nothing of the kid may show below the top of the bar, except the bit hidden behind it.
        /// Where he is wider than the bar he gets round corners. In the units of the characters, which are scaled.
        /// </summary>
        static Geometry AboveBar(double factor)
        {
            const double corner = 42;
            double width = VolumeBar.BarWidth / factor, left = (StageWidth - width) / 2;
            var visible = new GeometryGroup { FillRule = FillRule.Nonzero };
            visible.Children.Add(new RectangleGeometry(new Rect(0, 0, StageWidth, StageHeight - corner)));
            visible.Children.Add(new RectangleGeometry(new Rect(
                left - corner, StageHeight - 3 * corner, width + 2 * corner, 3 * corner), corner, corner));
            visible.Children.Add(new RectangleGeometry(new Rect(left, StageHeight, width, Behind / factor), 4 / factor, 4 / factor));
            visible.Freeze();
            return visible;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            NativeMethods.MakeClickThrough(new WindowInteropHelper(this).Handle);

            // A transparent window ends up in main memory anyway. Drawing there from the start is
            // smoother than drawing on the graphics card and copying every picture back.
            ((HwndSource)PresentationSource.FromVisual(this)).CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
        }

        /// <summary>Goes through a first, off-screen show: it takes some 300 ms that Play cannot afford.</summary>
        public void WarmUp()
        {
            Layout(new Point(-10000, -10000));
            Animate(DropTime + Beat); // with the wave at full size, so that its code is ready too
            Show();
            Dispatcher.BeginInvoke(new Action(delegate { if (!running) Hide(); }), DispatcherPriority.ApplicationIdle);
        }

        /// <summary>Volume shown by the bar.</summary>
        public int Level { set { bar.Level = value; } }

        /// <summary>Starts the animation, or restarts it. Call it right after starting the song.</summary>
        public void Play()
        {
            clock.Restart();
            songStarted = false;
            songOffset = 0;
            lastPosition = TimeSpan.Zero;

            bar.ApplyTheme();
            bar.Opacity = 0;
            PlaceOnBar();
            Animate(0);
            Show();
            if (!running) CompositionTarget.Rendering += OnRendering;
            running = true;
        }

        public void Stop()
        {
            if (!running) return;
            running = false;
            CompositionTarget.Rendering -= OnRendering;
            Hide();
            GC.Collect(); // the decoded sprites are unmanaged memory, the collector is in no hurry to free them
        }

        void PlaceOnBar()
        {
            double dpi = NativeMethods.SystemScale;
            Rect native;
            double centre, top;
            if (NativeMethods.TryFindVolumeFlyout(dpi, out native))
            {
                centre = (native.Left + native.Right) / 2;
                top = native.Top;
            }
            else
            {
                centre = SystemParameters.PrimaryScreenWidth / 2;
                top = SystemParameters.WorkArea.Bottom - VolumeBar.FlyoutHeight;
            }
            Layout(new Point(centre, top));
        }

        void OnRendering(object sender, EventArgs e)
        {
            // Skip refreshes on fast monitors: 60 to 110 pictures per second are plenty.
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now >= lastPicture && now - lastPicture < ShortestPicture) return;
            lastPicture = now;

            double t = SongTime();
            if (t >= End) { Stop(); return; }
            Animate(t);

            // Do not double the native bar while it slides in; by now it covers ours.
            bool nativeComing = t < .6 && NativeMethods.FlyoutVisible;
            bar.Opacity = nativeComing || t < .09 ? 0
                : t > ExitStart ? 1 - Ease(ExitStart + .1, End, t)
                : Math.Min(1, bar.Opacity + .3);
        }

        /// <summary>
        /// MediaPlayer.Position moves in coarse steps, so time comes from a stopwatch that is
        /// gently pulled towards it. Without sound the stopwatch alone drives the animation.
        /// </summary>
        double SongTime()
        {
            TimeSpan position = songPosition();
            double now = clock.Elapsed.TotalSeconds;
            if (position != lastPosition && position > TimeSpan.Zero)
            {
                double offset = position.TotalSeconds - now;
                songOffset = songStarted ? songOffset + (offset - songOffset) * .15 : offset;
                songStarted = true;
                lastPosition = position;
            }
            return Math.Max(0, now + songOffset);
        }

        void Animate(double t)
        {
            bool monster = t >= DropTime;
            int frame = (int)(t * Fps);
            ShowSprite(monster
                ? "monster" + (Clamp(frame, MonsterFirst, MonsterLast) - MonsterFirst).ToString("00")
                : "kid" + Math.Min(frame, KidFrames - 1).ToString("00"));

            double x = 0, y = 0, angle = 0, scaleX = 1, scaleY = 1;

            if (!monster)
            {
                y = 280 * (1 - BackOut(t / .32));            // jumps out from behind the bar
                angle = 2.5 * Math.Sin((t - DropTime) / Beat * Math.PI);
            }
            else
            {
                // Head bob: hits down on every half beat, harder on the beat, and leans to alternate sides.
                double half = (t - DropTime) / (Beat / 2);
                double hit = Math.Pow(Math.Abs(Math.Cos(half * Math.PI)), 3);
                double strength = (int)Math.Round(half) % 2 == 0 ? 1 : .6;
                double down = hit * strength;
                y = -20 + 30 * down;
                scaleX = 1 + .06 * down;
                scaleY = 1 - .09 * down;
                angle = 7 * Math.Cos(half * Math.PI);
                x = 7 * Math.Cos(half * Math.PI);

                double sinceDrop = t - DropTime, sinceBeat = sinceDrop % Beat;
                double pop = .25 * Math.Exp(-sinceDrop * 8) + .07 * Math.Exp(-sinceBeat * 9);
                scaleX += pop;
                scaleY += pop;
            }

            if (t > SpinStart && t < SpinEnd)
            {
                double turns;
                if (monster)
                {
                    double left = 1 - (t - DropTime) / (SpinEnd - DropTime);
                    turns = 2 - .25 * left * left * left;
                }
                else
                {
                    double p = (t - SpinStart) / (DropTime - SpinStart);
                    turns = 1.75 * p * p;                    // edge-on at the drop, when they swap
                    y -= 34 * Math.Sin(p * Math.PI);
                }
                scaleX *= Math.Cos(turns * 2 * Math.PI);
            }

            // The wave is the background of the monsters: it comes and goes with them.
            double size = BackOut((t - DropTime) / WaveGrowth);
            if (t > ExitStart) size *= 1 - Ease(ExitStart, End - .03, t);
            wave.Update(t - DropTime, size);
            if (monster)
            {
                scaleX *= Math.Min(1, size);
                scaleY *= Math.Min(1, size);
            }
            stage.Clip = monster ? wave.Body : kidArea;

            scale.ScaleX = scaleX;
            scale.ScaleY = scaleY;
            tilt.Angle = angle;
            move.X = x;
            move.Y = y;
        }

        void ShowSprite(string name)
        {
            if (name == currentSprite) return;
            currentSprite = name;
            // Decoded on demand (a few ms each): keeping all of them would take some 80 MB.
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".png"))
                sprite.Source = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }

        static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }

        static double Ease(double from, double to, double t)
        {
            double p = Math.Max(0, Math.Min(1, (t - from) / (to - from)));
            return p * p * (3 - 2 * p);
        }

        static double BackOut(double p)
        {
            if (p >= 1) return 1;
            if (p <= 0) return 0;
            double q = p - 1;
            return 1 + 2.4 * q * q * q + 1.4 * q * q;
        }
    }
}
