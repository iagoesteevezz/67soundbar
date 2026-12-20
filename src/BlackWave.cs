using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SixSeven
{
    /// <summary>
    /// Wave of black smoke that stands on the volume bar, behind the monsters. A solid body ripples
    /// and whips on every hit of the music; strands of smoke leave its edge, every beat throws a
    /// shock wave and a burst of drops. Smoke is computed pixel by pixel on every frame.
    /// The origin of the element is the middle of the top of the bar.
    /// </summary>
    class BlackWave : FrameworkElement
    {
        // ---- Shape of the body ----
        const double HalfWidth = 149, HalfHeight = 129;
        const double CentreHeight = 126;    // a little less than HalfHeight, so the foot hides behind the bar
        const double SquareTop = 2.3, SquareFoot = 5;   // 2 is an ellipse; more leaves room for the hands in the corners

        // ---- Smoke ----
        const float Inside = 70;            // how deep the grey swirls go into the body
        const float Reach = 92;             // longest strand, without the push of the hits
        const double ShockLife = .6, ShockReach = 86;
        const float FadeOut = 45;           // the smoke vanishes this close to the limits of its area
        const double MaxResolution = 1.5;   // pixels per unit; more is not noticeable in smoke

        const int Angles = 1024;            // steps of the outline table

        readonly double areaWidth, areaHeight;
        readonly int pixelWidth, pixelHeight;
        readonly float unit;                // size of a pixel
        readonly int[] pixels;
        readonly WriteableBitmap bitmap;
        readonly SmokeNoise smoke = new SmokeNoise(67, 4, 6), strands = new SmokeNoise(76, 8, 4);
        readonly float[] edge = new float[Angles + 1];
        readonly ParallelOptions threads = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };

        double time, size;

        /// <summary>Outline of the solid part, in the coordinates of the parent canvas.</summary>
        public Geometry Body { get; private set; }

        /// <param name="width">Room for the smoke, centred on the bar.</param>
        /// <param name="height">Room for the smoke above the bar.</param>
        public BlackWave(double width, double height)
        {
            areaWidth = width;
            areaHeight = height;
            double resolution = Math.Min(MaxResolution, NativeMethods.SystemScale);
            unit = (float)(1 / resolution);
            pixelWidth = (int)Math.Round(width * resolution);
            pixelHeight = (int)Math.Round(height * resolution);
            pixels = new int[pixelWidth * pixelHeight];
            bitmap = new WriteableBitmap(pixelWidth, pixelHeight, 96 * resolution, 96 * resolution, PixelFormats.Pbgra32, null);
            IsHitTestVisible = false;
        }

        /// <param name="sinceDrop">Seconds since the drop.</param>
        /// <param name="size">0 hidden, 1 full size.</param>
        public void Update(double sinceDrop, double size)
        {
            time = sinceDrop;
            this.size = Math.Max(0, size);
            var pose = new Pose(time, this.size);
            for (int i = 0; i <= Angles; i++) edge[i] = (float)Radius(2 * Math.PI * i / Angles - Math.PI, pose);
            Body = Outline(pose);
            if (this.size >= .02) RenderSmoke(pose);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            if (size < .02) return;
            drawing.DrawImage(bitmap, new Rect(-areaWidth / 2, -areaHeight, areaWidth, areaHeight));
            DrawDrops(drawing);
        }

        // ---- Movement ----

        /// <summary>Everything that depends only on the moment of the music.</summary>
        struct Pose
        {
            public readonly double Time, Size, Hit, Beats, Grow, Lean;

            /// <summary>Distance travelled by the smoke: it drifts outwards and every hit pushes it.</summary>
            public readonly double Flow;

            public Pose(double time, double size)
            {
                // Same rhythm as the head: a hit every half beat, the one on the beat is stronger.
                double half = Overlay.Beat / 2;
                double number = Math.Floor(time / half), age = time - number * half;
                double strength = number % 2 == 0 ? 1 : .6;
                Time = time;
                Size = size;
                Hit = strength * Math.Exp(-age * 9);
                Beats = time / Overlay.Beat * 2 * Math.PI;
                Grow = size * (1 + .07 * Hit + (time > 0 ? .16 * Math.Exp(-time * 7) : 0));
                Lean = 20 * Math.Cos(time / half * Math.PI) * size;
                Flow = 70 * time + 34 * (Math.Ceiling(number / 2) + .6 * Math.Floor(number / 2) + strength * (1 - Math.Exp(-age * 9)));
            }
        }

        /// <summary>Calm near the bar, so that the foot stays put.</summary>
        static double Freedom(double sin) { return Math.Max(0, Math.Min(1, (sin + .78) / .6)); }

        static double Radius(double angle, Pose pose)
        {
            double cos = Math.Abs(Math.Cos(angle)), sin = Math.Sin(angle);
            double square = sin > 0 ? SquareTop : SquareFoot;
            double round = Math.Pow(Math.Pow(cos, square) + Math.Pow(Math.Abs(sin), square), -1 / square);
            double wave = .50 * Math.Sin(5 * angle + pose.Beats)
                        + .32 * Math.Sin(8 * angle - 1.37 * pose.Beats + 1)
                        + .24 * Math.Sin(13 * angle + 2.21 * pose.Beats + 2);
            double x = Math.Cos(angle) * round * HalfWidth, y = sin * round * HalfHeight;
            return Math.Sqrt(x * x + y * y) + (9 + 13 * pose.Hit) * wave * Freedom(sin);
        }

        static Point Place(double angle, double radius, Pose pose)
        {
            double height = CentreHeight + Math.Sin(angle) * radius;
            return new Point(
                Math.Cos(angle) * radius * pose.Grow + pose.Lean * Math.Max(0, height) / 290,
                -height * pose.Grow);
        }

        Geometry Outline(Pose pose)
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                for (int i = 0; i < Angles; i += 4)
                {
                    Point point = Place(2 * Math.PI * i / Angles - Math.PI, edge[i], pose);
                    if (i == 0) context.BeginFigure(point, true, true);
                    else context.LineTo(point, false, true);
                }
            }
            geometry.Transform = new TranslateTransform(Canvas.GetLeft(this), Canvas.GetTop(this));
            return geometry;
        }

        // ---- Smoke ----

        void RenderSmoke(Pose pose)
        {
            float grow = (float)pose.Grow, lean = (float)(pose.Lean / 290 / pose.Grow), hit = (float)pose.Hit;
            float flow = (float)pose.Flow, drift = (float)(pose.Time * 22);

            double shock = (pose.Time - Math.Floor(pose.Time / Overlay.Beat) * Overlay.Beat) / ShockLife;
            float shockAt = (float)(ShockReach * (1 - (1 - shock) * (1 - shock)));
            float shockWidth = (float)(9 + 22 * shock);
            float shockAlpha = shock < 1 ? (float)(.85 * Math.Pow(1 - shock, 1.4)) : 0;
            float farthest = Math.Max(Reach + 32, shockAlpha > 0 ? shockAt + shockWidth : 0);

            Parallel.For(0, pixelHeight, threads, row =>
            {
                float height = (pixelHeight - row - .5f) * unit / grow;
                float dy = height - (float)CentreHeight;
                int index = row * pixelWidth;
                for (int column = 0; column < pixelWidth; column++, index++)
                {
                    // Back to the body at rest: distance to its edge, and angle around it.
                    float dx = ((column + .5f - pixelWidth * .5f) * unit) / grow - lean * height;
                    float radius = (float)Math.Sqrt(dx * dx + dy * dy);
                    float turn = Turn(dy, dx) * Angles;
                    int step = (int)turn;
                    float s = radius - (edge[step] + (turn - step) * (edge[step + 1] - edge[step]));

                    if (s < -Inside) { pixels[index] = unchecked((int)0xFF000000); continue; }
                    if (s > farthest) { pixels[index] = 0; continue; }

                    float free = radius < 1 ? 1 : Math.Max(0, Math.Min(1, (dy / radius + .78f) / .6f));
                    float u = turn * (SmokeNoise.Size / (float)Angles); // once around is one tile
                    float v = radius * .9f - flow;

                    // Noise bent by noise gives curls; stretched along the radius it gives strands.
                    float bend = smoke.At(u + drift, v * .55f);
                    float cloud = smoke.At(2 * u + 150 * bend, v * .7f + 110 * bend);
                    float strand = 1 - Math.Abs(2 * strands.At(2 * u + 120 * bend, v * .38f - 70 * bend) - 1);

                    float alpha, grey;
                    if (s <= 0)
                    {
                        alpha = 1;
                        float depth = 1 + s / Inside;
                        grey = depth * depth * (46 * strand * strand * strand * cloud + 12 * cloud) * free;
                    }
                    else
                    {
                        // The smoke survives where its density beats the distance to the body.
                        float reach = 4 + free * (26 + (Reach - 30) * bend + 32 * hit);
                        float q = s / reach;
                        float density = .45f * cloud + .65f * strand * strand;
                        alpha = q < 1 ? Clamp((density - .8f * q) * 2.4f + (1 - 7 * q)) * (1 - q) * (1 + q) : 0;

                        // Thin haze further out, only where the smoke is thick.
                        float far = Math.Max(0, 1 - s / (Reach + 32));
                        alpha += (1 - alpha) * far * far * free * Clamp((cloud - .35f) * 1.3f) * .62f;
                        grey = (40 * strand * strand * cloud + 8 * cloud) * free;

                        float ring = s > shockAt ? (s - shockAt) / shockWidth : (shockAt - s) / (3.2f * shockWidth); // with a wake
                        if (ring < 1 && shockAlpha > 0)
                        {
                            float torn = Clamp((density - .22f) * 2.2f);
                            float front = (1 - ring) * (1 - ring) * shockAlpha * torn * free;
                            alpha += (1 - alpha) * front;
                        }

                        // Nothing may be cut by the limits of the window.
                        float border = Math.Min(Math.Min(column, pixelWidth - 1 - column), row) * unit;
                        alpha *= Clamp(border / FadeOut);
                    }
                    int a = (int)(alpha * 255 + .5f), g = (int)(grey * alpha);
                    pixels[index] = a << 24 | g << 16 | g << 8 | g;
                }
            });
            bitmap.WritePixels(new Int32Rect(0, 0, pixelWidth, pixelHeight), pixels, pixelWidth * 4, 0);
        }

        static float Clamp(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }

        /// <summary>Angle as a fraction of a turn, 0 at -180 degrees. Math.Atan2 is too slow to call per pixel.</summary>
        static float Turn(float y, float x)
        {
            float ax = Math.Abs(x), ay = Math.Abs(y);
            float ratio = Math.Min(ax, ay) / (Math.Max(ax, ay) + 1e-9f), square = ratio * ratio;
            float angle = ((-.0464964749f * square + .15931422f) * square - .327622764f) * square * ratio + ratio;
            if (ay > ax) angle = 1.57079637f - angle;
            if (x < 0) angle = 3.14159274f - angle;
            if (y < 0) angle = -angle;
            return Math.Max(0, Math.Min(.99999f, angle * .159154943f + .5f));
        }

        // ---- Drops ----

        void DrawDrops(DrawingContext drawing)
        {
            double half = Overlay.Beat / 2;
            int last = (int)Math.Floor(time / half);
            for (int hit = Math.Max(0, last - 2); hit <= last; hit++)
            {
                double age = time - hit * half;
                var pose = new Pose(hit * half, size);
                int count = hit % 2 == 0 ? 46 : 20;
                var random = new Random(hit * 977 + 67); // same drops every time this moment is drawn
                for (int i = 0; i < count; i++)
                {
                    double angle = Math.PI * (-.12 + 1.24 * random.NextDouble());
                    double speed = 70 + 330 * Math.Pow(random.NextDouble(), 2);
                    double life = .28 + .42 * random.NextDouble();
                    double radius = .7 + 2.6 * Math.Pow(random.NextDouble(), 2.5);
                    double turn = (random.NextDouble() - .5) * .5;
                    double p = age / life;
                    if (p >= 1) continue;

                    // Fast start, then the air stops them; they leave a tail while they are fast.
                    double travelled = speed * (1 - Math.Exp(-4.5 * age)) / 4.5, velocity = speed * Math.Exp(-4.5 * age);
                    Point at = Place(angle + turn * p * .3, Radius(angle, pose) + 6 + travelled, pose);
                    double width = radius * (1 - p * p) * size, length = width + velocity * .022 * size;

                    double degrees = -angle * 180 / Math.PI;
                    drawing.PushTransform(new RotateTransform(degrees, at.X, at.Y));
                    drawing.DrawEllipse(Brushes.Black, null, at, length, width);
                    drawing.Pop();
                }
            }
        }
    }
}
