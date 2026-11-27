namespace TahoeCompanion.Core
{
    // attribute colour bands for the 1-20 scale: 1-5 low, 6-10 normal, 11-15 good, 16-20 high. the game picks the
    // colour from its own categories; the companion hands it a representative value of the wanted band, so the
    // game's own (theme mapped) colour for that band comes back. anything outside 1-20 is left to the game
    public static class AttributeScale
    {
        public const int Low = 0, Normal = 1, Good = 2, High = 3;

        public static int? Band(int value)
        {
            if (value < 1 || value > 20) return null;
            if (value <= 5) return Low;
            if (value <= 10) return Normal;
            if (value <= 15) return Good;
            return High;
        }

        // representatives: one stock value per band, inside the stock category whose colour that band uses
        public static int? Representative(int value, int[] reps)
        {
            var b = Band(value);
            if (b == null || reps == null || reps.Length != 4) return null;
            return reps[b.Value];
        }

        // text colour per band, our own scale (the stock one follows the game's colour presets): grey / label /
        // amber / green like the dark theme, but each colour at 4:1 or more on the light groups (the stock amber
        // and a light green read as washed out)
        private static readonly string[] LightText = { "#6E6E73", "#1D1D1F", "#C05800", "#007A33" };
        private static readonly string[] DarkText = { "#98989D", "#F2F2F7", "#FFD60A", "#30D158" };

        public static string TextColour(int band, bool light) => (light ? LightText : DarkText)[band];

        // reads "1,8,12,20" style config; anything malformed gives null (feature stays off)
        public static int[]? ParseReps(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var parts = text!.Split(',');
            if (parts.Length != 4) return null;
            var r = new int[4];
            for (var i = 0; i < 4; i++)
            {
                if (!int.TryParse(parts[i].Trim(), out r[i]) || r[i] < 1 || r[i] > 20) return null;
            }
            return r;
        }
    }
}
