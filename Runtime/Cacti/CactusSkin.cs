using UnityEngine;

namespace Flora
{
    /// <summary>
    /// A skin texture for <c>Flora/Cactus</c>, one rib across, drawn in code: felt areoles down the ridge, each with a star of short radial spines and
    /// a few long central ones pointing down. Mask: r - spine, g - felt, b - skin grain. The textures have mip maps, so
    /// far away the spines blend into a pale haze over the ridges instead of flickering. Put the textures on the
    /// material's skin slots, or save the pixels as texture files of your own (mask and relief are linear, not sRGB).
    /// </summary>
    public static class CactusSkin
    {
        // One tile is one rib across and this many areoles along it; sizes are centimetres on a rib this wide.
        public const int AreolesPerTile = 4;
        private const float RibWidthCm = 9f;
        private const float TileLengthCm = 10f;
        private const float FeltRadiusCm = 0.45f;
        private const float FeltHeight = 0.5f;
        private const int RadialSpines = 18;
        private const int CentralSpines = 4;
        private const float RadialLengthCm = 2f;
        private const float CentralLengthCm = 4f;
        private const float SpineLengthJitter = 0.45f;
        private const float SpineHalfWidthCm = 0.07f;
        private const float CentralWidthShare = 1.5f;
        private const float SpineHeight = 0.8f;
        // Central spines point down within this angle either side, radians.
        private const float CentralSpread = 0.9f;
        private const float AreoleJitterCm = 0.3f;
        private const float GrainStrength = 0.25f;
        private const float GrainPerCm = 1.7f;
        private const float ReliefStrength = 2.5f;
        private const int AnisoLevel = 8;
        private const float Half = 0.5f;
        private const float FullTurn = 2f * Mathf.PI;

        public const int Width = 128;
        public const int Height = 256;

        public static (Texture2D mask, Texture2D normal) Bake(uint seed)
        {
            var (mask, normal) = Draw(seed);
            return (Finish(mask, "Cactus skin"), Finish(normal, "Cactus skin relief"));
        }

        /// <summary>Pixels of the mask and the relief, <see cref="Width"/> by <see cref="Height"/>, rows from the bottom.</summary>
        public static (Color32[] mask, Color32[] normal) Draw(uint seed)
        {
            var random = new FloraRandom(seed);
            var spine = new float[Width * Height];
            var felt = new float[Width * Height];
            var pixelCm = Mathf.Max(RibWidthCm / Width, TileLengthCm / Height);
            for (var areole = 0; areole < AreolesPerTile; areole++)
            {
                var centre = new Vector2(RibWidthCm * Half + random.Range(-AreoleJitterCm, AreoleJitterCm) * Half,
                    (areole + Half) * TileLengthCm / AreolesPerTile + random.Range(-AreoleJitterCm, AreoleJitterCm));
                var spines = new (Vector2 tip, float width)[RadialSpines + CentralSpines];
                for (var radial = 0; radial < RadialSpines; radial++)
                {
                    var angle = (radial + random.Value()) * FullTurn / RadialSpines;
                    var length = RadialLengthCm * random.Range(1f - SpineLengthJitter, 1f);
                    spines[radial] = (new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length, SpineHalfWidthCm);
                }

                for (var central = 0; central < CentralSpines; central++)
                {
                    var angle = -Mathf.PI * Half + random.Range(-CentralSpread, CentralSpread);
                    var length = CentralLengthCm * random.Range(1f - SpineLengthJitter, 1f);
                    spines[RadialSpines + central] = (new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length, SpineHalfWidthCm * CentralWidthShare);
                }

                Draw(spine, felt, centre, spines, pixelCm);
            }

            return (MaskPixels(spine, felt, ref random), NormalPixels(spine, felt));
        }

        private static void Draw(float[] spine, float[] felt, Vector2 centre, (Vector2 tip, float width)[] spines, float pixelCm)
        {
            for (var row = 0; row < Height; row++)
            for (var column = 0; column < Width; column++)
            {
                var point = new Vector2((column + Half) * RibWidthCm / Width, (row + Half) * TileLengthCm / Height);
                // The tile repeats along the rib: a spine near its end shows at the other end too.
                var offset = point - centre;
                offset.y -= Mathf.Round(offset.y / TileLengthCm) * TileLengthCm;
                var index = row * Width + column;
                var feltDistance = offset.magnitude / FeltRadiusCm;
                if (feltDistance < 1f) felt[index] = Mathf.Max(felt[index], Mathf.Sqrt(1f - feltDistance * feltDistance));
                foreach (var (tip, width) in spines)
                {
                    var along = Mathf.Clamp01(Vector2.Dot(offset, tip) / tip.sqrMagnitude);
                    var distance = (offset - tip * along).magnitude;
                    // Spines taper to the tip.
                    var halfWidth = width * (1f - along * Half);
                    var cover = Mathf.Clamp01((halfWidth + pixelCm * Half - distance) / pixelCm);
                    spine[index] = Mathf.Max(spine[index], cover);
                }
            }
        }

        private static Color32[] MaskPixels(float[] spine, float[] felt, ref FloraRandom random)
        {
            var pixels = new Color32[Width * Height];
            var grainPhase = random.Value() * FullTurn;
            for (var row = 0; row < Height; row++)
            for (var column = 0; column < Width; column++)
            {
                var index = row * Width + column;
                var across = (column + Half) * RibWidthCm / Width;
                var grain = Half + GrainStrength * Mathf.Sin(across * GrainPerCm * FullTurn + grainPhase) * Half;
                pixels[index] = new Color(spine[index], felt[index], grain, 1f);
            }

            return pixels;
        }

        private static Color32[] NormalPixels(float[] spine, float[] felt)
        {
            var heights = new float[Width * Height];
            for (var index = 0; index < heights.Length; index++)
                heights[index] = felt[index] * FeltHeight + spine[index] * SpineHeight;
            var pixels = new Color32[Width * Height];
            for (var row = 0; row < Height; row++)
            for (var column = 0; column < Width; column++)
            {
                var left = heights[row * Width + (column + Width - 1) % Width];
                var right = heights[row * Width + (column + 1) % Width];
                var below = heights[(row + Height - 1) % Height * Width + column];
                var above = heights[(row + 1) % Height * Width + column];
                var normal = new Vector3((left - right) * ReliefStrength, (below - above) * ReliefStrength, 1f).normalized;
                pixels[row * Width + column] = new Color(normal.x * Half + Half, normal.y * Half + Half, normal.z * Half + Half, 1f);
            }

            return pixels;
        }

        private static Texture2D Finish(Color32[] pixels, string name)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true, true)
            {
                name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = AnisoLevel,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
