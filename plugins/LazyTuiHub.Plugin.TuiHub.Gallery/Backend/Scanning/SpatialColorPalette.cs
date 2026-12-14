using System.Runtime.InteropServices;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class SpatialColorPalette
{
    internal const int GridEdge = 5;
    internal const int CellCount = GridEdge * GridEdge;
    internal const int ColorCount = 18;
    internal const int BlobLength = CellCount * ColorCount;
    internal const int SampleEdge = 100;
    internal const int CellEdge = SampleEdge / GridEdge;
    internal const int PixelsPerCell = CellEdge * CellEdge;
    internal const double NeighborWeight = 0.75;
    internal const double MaxNormalizedDistance = 0.75;

    private const int RgbaStride = 4;
    private const int ExpectedRgbaBytes = SampleEdge * SampleEdge * RgbaStride;
    private const int RedOffset = 0;
    private const int GreenOffset = 1;
    private const int BlueOffset = 2;
    private const int AlphaOffset = 3;
    private const int LutSize = 256;
    private const int ByteMaxInt = 255;
    private const float ByteMaxFloat = 255f;
    private const double ByteMaxDouble = 255.0;
    private const float GaussianSigma = 0.15f;
    private const float TwoSigmaSquared = 2f * GaussianSigma * GaussianSigma;
    private const int HexDigitOffset = 10;

    private const double SrgbLinearThreshold = 0.04045;
    private const double SrgbLowDivisor = 12.92;
    private const double SrgbGammaOffset = 0.055;
    private const double SrgbGammaScale = 1.055;
    private const double SrgbGammaExponent = 2.4;

    private const float LmsLRed = 0.4122214708f;
    private const float LmsLGreen = 0.5363325363f;
    private const float LmsLBlue = 0.0514459929f;
    private const float LmsMRed = 0.2119034982f;
    private const float LmsMGreen = 0.6806995451f;
    private const float LmsMBlue = 0.1073969566f;
    private const float LmsSRed = 0.0883024619f;
    private const float LmsSGreen = 0.2817188376f;
    private const float LmsSBlue = 0.6299787005f;

    private const float LabLL = 0.2104542553f;
    private const float LabLM = 0.7936177850f;
    private const float LabLS = -0.0040720468f;
    private const float LabAL = 1.9779984951f;
    private const float LabAM = -2.4285922050f;
    private const float LabAS = 0.4505937099f;
    private const float LabBL = 0.0259040371f;
    private const float LabBM = 0.7827717662f;
    private const float LabBS = -0.8086757660f;

    private static readonly (byte R, byte G, byte B)[] PaletteRgb =
    [
        (0x14, 0x14, 0x14),
        (0x52, 0x52, 0x5B),
        (0xA1, 0xA1, 0xAA),
        (0xFA, 0xFA, 0xFA),
        (0xE5, 0x39, 0x35),
        (0x8E, 0x24, 0x30),
        (0xF5, 0x7C, 0x00),
        (0xFD, 0xD8, 0x35),
        (0x8B, 0xC3, 0x4A),
        (0x2E, 0x7D, 0x32),
        (0x00, 0xAC, 0xC1),
        (0x29, 0xB6, 0xF6),
        (0x1E, 0x3A, 0x8A),
        (0x7E, 0x57, 0xC2),
        (0xD8, 0x1B, 0x60),
        (0xF4, 0x8F, 0xB1),
        (0xF3, 0xCF, 0xB6),
        (0x79, 0x55, 0x48),
    ];

    private static readonly float[] SrgbToLinearLut = BuildSrgbLut();
    private static readonly OklabColor[] AnchorOklab = BuildAnchorOklab();
    private static readonly int[][] FourNeighbors = BuildFourNeighbors();

    public static byte[] Extract(ReadOnlySpan<byte> unpremulRgba100x100)
    {
        if (unpremulRgba100x100.Length < ExpectedRgbaBytes)
            throw new ArgumentException(
                $"Expected at least {ExpectedRgbaBytes} unpremultiplied RGBA bytes.",
                nameof(unpremulRgba100x100)
            );

        var result = new byte[BlobLength];
        for (var gy = 0; gy < GridEdge; gy++)
        {
            for (var gx = 0; gx < GridEdge; gx++)
            {
                var cell = gy * GridEdge + gx;
                ExtractCell(unpremulRgba100x100, gx, gy, result.AsSpan(cell * ColorCount, ColorCount));
            }
        }
        return result;
    }

    public static ColorCellQuery[] ParseGrid(string? colorGrid)
    {
        if (string.IsNullOrWhiteSpace(colorGrid))
            return [];

        var trimmed = colorGrid.Trim();
        if (trimmed.Length != CellCount)
            throw new ArgumentException($"Color grid must contain exactly {CellCount} characters.", nameof(colorGrid));

        var parsed = new List<ColorCellQuery>(CellCount);
        for (var cell = 0; cell < CellCount; cell++)
        {
            var token = trimmed[cell];
            if (token is '.' or '-')
                continue;

            var colorIndex = ParseColorToken(token);
            if (colorIndex < 0)
                throw new ArgumentException($"Invalid color token '{token}' at grid cell {cell}.", nameof(colorGrid));

            parsed.Add(new ColorCellQuery(cell, colorIndex));
        }

        return [.. parsed];
    }

    public static double ScoreDistance(
        ReadOnlySpan<byte> blob,
        ReadOnlySpan<ColorCellQuery> painted,
        double maxAllowedMeanDistance
    )
    {
        if (blob.Length != BlobLength || painted.IsEmpty)
            return double.PositiveInfinity;

        var cappedMean = Math.Min(maxAllowedMeanDistance, MaxNormalizedDistance);
        var maxSumSq = cappedMean * painted.Length;
        var sumSq = 0.0;

        foreach (var query in painted)
        {
            var direct = blob[query.Cell * ColorCount + query.Color];
            var maxNeighbor = MaxNeighborAffinity(blob, query.Cell, query.Color);
            var effective = Math.Max(direct, NeighborWeight * maxNeighbor) / ByteMaxDouble;
            var delta = 1.0 - effective;
            sumSq += delta * delta;
            if (sumSq > maxSumSq)
                return double.PositiveInfinity;
        }

        return sumSq / painted.Length;
    }

    private static void ExtractCell(ReadOnlySpan<byte> rgba, int cellX, int cellY, Span<byte> destination)
    {
        Span<float> sums = stackalloc float[ColorCount];
        var startY = cellY * CellEdge;
        var startX = cellX * CellEdge;

        for (var dy = 0; dy < CellEdge; dy++)
        {
            var rowOffset = (startY + dy) * SampleEdge * RgbaStride;
            for (var dx = 0; dx < CellEdge; dx++)
            {
                var idx = rowOffset + (startX + dx) * RgbaStride;
                var alphaByte = rgba[idx + AlphaOffset];
                if (alphaByte == 0)
                    continue;

                AccumulatePixel(
                    rgba[idx + RedOffset],
                    rgba[idx + GreenOffset],
                    rgba[idx + BlueOffset],
                    alphaByte / ByteMaxFloat,
                    sums
                );
            }
        }

        for (var color = 0; color < ColorCount; color++)
        {
            var affinity = sums[color] / PixelsPerCell;
            var quantized = (int)MathF.Round(affinity * ByteMaxFloat);
            destination[color] = (byte)Math.Clamp(quantized, 0, ByteMaxInt);
        }
    }

    private static void AccumulatePixel(byte r, byte g, byte b, float alpha, Span<float> sums)
    {
        var pixel = ToOklab(r, g, b);
        for (var color = 0; color < ColorCount; color++)
        {
            var anchor = AnchorOklab[color];
            var dl = pixel.L - anchor.L;
            var da = pixel.A - anchor.A;
            var db = pixel.B - anchor.B;
            var distSq = dl * dl + da * da + db * db;
            sums[color] += alpha * MathF.Exp(-distSq / TwoSigmaSquared);
        }
    }

    private static int MaxNeighborAffinity(ReadOnlySpan<byte> blob, int cell, int color)
    {
        var best = 0;
        foreach (var neighbor in FourNeighbors[cell])
        {
            var value = blob[neighbor * ColorCount + color];
            if (value > best)
                best = value;
        }
        return best;
    }

    private static int ParseColorToken(char token) =>
        token switch
        {
            >= '0' and <= '9' => token - '0',
            >= 'a' and <= 'h' => HexDigitOffset + (token - 'a'),
            >= 'A' and <= 'H' => HexDigitOffset + (token - 'A'),
            _ => -1,
        };

    private static OklabColor ToOklab(byte r, byte g, byte b)
    {
        var lr = SrgbToLinearLut[r];
        var lg = SrgbToLinearLut[g];
        var lb = SrgbToLinearLut[b];

        var l = MathF.Cbrt(LmsLRed * lr + LmsLGreen * lg + LmsLBlue * lb);
        var m = MathF.Cbrt(LmsMRed * lr + LmsMGreen * lg + LmsMBlue * lb);
        var s = MathF.Cbrt(LmsSRed * lr + LmsSGreen * lg + LmsSBlue * lb);

        return new(
            L: LabLL * l + LabLM * m + LabLS * s,
            A: LabAL * l + LabAM * m + LabAS * s,
            B: LabBL * l + LabBM * m + LabBS * s
        );
    }

    private static float[] BuildSrgbLut()
    {
        var lut = new float[LutSize];
        for (var i = 0; i < LutSize; i++)
        {
            var normalized = i / ByteMaxDouble;
            var linear =
                normalized <= SrgbLinearThreshold
                    ? normalized / SrgbLowDivisor
                    : Math.Pow((normalized + SrgbGammaOffset) / SrgbGammaScale, SrgbGammaExponent);
            lut[i] = (float)linear;
        }
        return lut;
    }

    private static OklabColor[] BuildAnchorOklab()
    {
        var anchors = new OklabColor[PaletteRgb.Length];
        for (var i = 0; i < PaletteRgb.Length; i++)
        {
            var (r, g, b) = PaletteRgb[i];
            anchors[i] = ToOklab(r, g, b);
        }
        return anchors;
    }

    private static int[][] BuildFourNeighbors()
    {
        var table = new int[CellCount][];
        for (var y = 0; y < GridEdge; y++)
        {
            for (var x = 0; x < GridEdge; x++)
            {
                var list = new List<int>(RgbaStride);
                if (y > 0)
                    list.Add((y - 1) * GridEdge + x);
                if (y + 1 < GridEdge)
                    list.Add((y + 1) * GridEdge + x);
                if (x > 0)
                    list.Add(y * GridEdge + (x - 1));
                if (x + 1 < GridEdge)
                    list.Add(y * GridEdge + (x + 1));
                table[y * GridEdge + x] = [.. list];
            }
        }
        return table;
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ColorCellQuery(int Cell, int Color);

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct OklabColor(float L, float A, float B);
}
