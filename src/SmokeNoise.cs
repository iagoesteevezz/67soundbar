using System;

namespace SixSeven
{
    /// <summary>Fractal noise in a square that tiles in both directions, for cheap lookups per pixel.</summary>
    class SmokeNoise
    {
        public const int Size = 512;
        const int Mask = Size - 1;

        readonly float[] values = new float[Size * Size];

        public SmokeNoise(int seed, int firstCells, int octaves)
        {
            var random = new Random(seed);
            float amplitude = 1;
            for (int cells = firstCells; octaves > 0; octaves--, cells *= 2, amplitude *= .55f)
                AddOctave(random, cells, amplitude);

            // Stretch to 0..1 by rank, so that every level is equally common and thresholds are predictable.
            var sorted = (float[])values.Clone();
            Array.Sort(sorted);
            for (int i = 0; i < values.Length; i++)
            {
                int rank = Array.BinarySearch(sorted, values[i]);
                values[i] = Math.Abs(rank) / (float)values.Length;
            }
        }

        void AddOctave(Random random, int cells, float amplitude)
        {
            // Gradient noise on a lattice that wraps around.
            var gx = new float[cells * cells];
            var gy = new float[cells * cells];
            for (int i = 0; i < gx.Length; i++)
            {
                double a = random.NextDouble() * 2 * Math.PI;
                gx[i] = (float)Math.Cos(a);
                gy[i] = (float)Math.Sin(a);
            }
            for (int y = 0; y < Size; y++)
            {
                float fy = (y + .5f) * cells / Size;
                int y0 = (int)fy, y1 = (y0 + 1) % cells;
                fy -= y0;
                float sy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
                for (int x = 0; x < Size; x++)
                {
                    float fx = (x + .5f) * cells / Size;
                    int x0 = (int)fx, x1 = (x0 + 1) % cells;
                    fx -= x0;
                    float sx = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
                    int a = y0 * cells + x0, b = y0 * cells + x1, c = y1 * cells + x0, d = y1 * cells + x1;
                    float top = gx[a] * fx + gy[a] * fy;
                    top += sx * (gx[b] * (fx - 1) + gy[b] * fy - top);
                    float bottom = gx[c] * fx + gy[c] * (fy - 1);
                    bottom += sx * (gx[d] * (fx - 1) + gy[d] * (fy - 1) - bottom);
                    values[y * Size + x] += amplitude * (top + sy * (bottom - top));
                }
            }
        }

        /// <summary>Interpolated value, 0 to 1. One tile is <see cref="Size"/> units; coordinates must be above -100000.</summary>
        public float At(float u, float v)
        {
            u += 131072; v += 131072; // a multiple of Size: makes them positive, so the casts round down
            int x = (int)u, y = (int)v;
            float fx = u - x, fy = v - y;
            int row0 = (y & Mask) * Size, row1 = ((y + 1) & Mask) * Size;
            int x0 = x & Mask, x1 = (x + 1) & Mask;
            float top = values[row0 + x0] + fx * (values[row0 + x1] - values[row0 + x0]);
            float bottom = values[row1 + x0] + fx * (values[row1 + x1] - values[row1 + x0]);
            return top + fy * (bottom - top);
        }
    }
}
