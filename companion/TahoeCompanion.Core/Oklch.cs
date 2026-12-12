using System;

namespace TahoeCompanion.Core
{
    public readonly record struct Rgb(byte R, byte G, byte B);

    // sRGB <-> OKLCH, with chroma clipping back into gamut
    public static class Oklch
    {
        public static (double L, double C, double H) FromRgb(Rgb c)
        {
            var (l, a, b) = ToOklab(Lin(c.R), Lin(c.G), Lin(c.B));
            var chroma = Math.Sqrt(a * a + b * b);
            var hue = chroma < 1e-6 ? 0 : Math.Atan2(b, a) * 180 / Math.PI;
            if (hue < 0) hue += 360;
            return (l, chroma, hue);
        }

        public static Rgb ToRgb(double L, double C, double H)
        {
            var rad = H * Math.PI / 180;
            // reduce chroma until the colour fits in sRGB
            for (var i = 0; i < 24; i++)
            {
                var (r, g, b) = FromOklab(L, C * Math.Cos(rad), C * Math.Sin(rad));
                if (InRange(r) && InRange(g) && InRange(b))
                    return new Rgb(ToByte(r), ToByte(g), ToByte(b));
                C *= 0.85;
            }
            var (r2, g2, b2) = FromOklab(L, 0, 0);
            return new Rgb(ToByte(r2), ToByte(g2), ToByte(b2));
        }

        // linear srgb of an oklch colour, no gamut handling (for gamut checks)
        public static (double R, double G, double B) ToLinear(double L, double C, double H)
        {
            var rad = H * Math.PI / 180;
            return FromOklab(L, C * Math.Cos(rad), C * Math.Sin(rad));
        }

        // to 8 bit without touching the chroma; the caller makes sure it fits
        public static Rgb ToRgbExact(double L, double C, double H)
        {
            var (r, g, b) = ToLinear(L, C, H);
            return new Rgb(ToByte(r), ToByte(g), ToByte(b));
        }

        private static bool InRange(double v) => v >= -0.002 && v <= 1.002;

        private static byte ToByte(double lin)
        {
            lin = Math.Clamp(lin, 0, 1);
            var s = lin <= 0.0031308 ? 12.92 * lin : 1.055 * Math.Pow(lin, 1 / 2.4) - 0.055;
            return (byte)Math.Clamp((int)Math.Round(s * 255), 0, 255);
        }

        private static double Lin(byte v)
        {
            var c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static (double, double, double) ToOklab(double r, double g, double b)
        {
            var l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
            var m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
            var s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
            return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                    1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                    0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
        }

        private static (double, double, double) FromOklab(double L, double a, double b)
        {
            var l = Math.Pow(L + 0.3963377774 * a + 0.2158037573 * b, 3);
            var m = Math.Pow(L - 0.1055613458 * a - 0.0638541728 * b, 3);
            var s = Math.Pow(L - 0.0894841775 * a - 1.2914855480 * b, 3);
            return (4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
                    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
                    -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
        }
    }
}
