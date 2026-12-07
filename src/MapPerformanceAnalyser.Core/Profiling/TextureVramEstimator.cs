namespace MapPerformanceAnalyser.Core.Profiling;

/// <summary>
/// Estimates GPU VRAM footprint and flags common CarX DRO2 / Unity texture issues
/// (non-power-of-two dimensions, uncompressed RGBA32/RGB24, oversized > 2048px).
/// </summary>
public static class TextureVramEstimator
{
    public const int OversizedDimensionThreshold = 2048;

    public static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;

    public static bool IsOversized(int width, int height) =>
        width > OversizedDimensionThreshold || height > OversizedDimensionThreshold;

    public static bool IsCompressedFormat(string formatName)
    {
        if (string.IsNullOrWhiteSpace(formatName))
            return false;

        string f = formatName.Trim().ToUpperInvariant();
        return f.Contains("DXT")
            || f.Contains("BC4")
            || f.Contains("BC5")
            || f.Contains("BC6")
            || f.Contains("BC7")
            || f.Contains("ETC")
            || f.Contains("ASTC")
            || f.Contains("PVRTC")
            || f.Contains("CRUNCHED");
    }

    /// <summary>
    /// Returns estimated bits per pixel for common Unity TextureFormat names.
    /// </summary>
    public static double GetBitsPerPixel(string formatName)
    {
        if (string.IsNullOrWhiteSpace(formatName))
            return 32.0;

        string f = formatName.Trim().ToUpperInvariant();

        if (f.Contains("DXT1") || f.Contains("BC4") || f.Contains("ETC_RGB4") || f.Contains("ETC2_RGB"))
            return 4.0;

        if (f.Contains("DXT5") || f.Contains("BC5") || f.Contains("BC6") || f.Contains("BC7") || f.Contains("ETC2_RGBA8"))
            return 8.0;

        if (f.Contains("ASTC_4X4")) return 8.0;
        if (f.Contains("ASTC_6X6")) return 3.56;
        if (f.Contains("ASTC_8X8")) return 2.0;

        if (f == "ALPHA8" || f == "R8")
            return 8.0;

        if (f == "RGB565" || f == "RGBA4444" || f == "R16" || f == "RHAlf".ToUpperInvariant() || f == "RG16")
            return 16.0;

        if (f == "RGB24")
            return 24.0;

        if (f == "RGBA32" || f == "ARGB32" || f == "BGRA32" || f == "RFLOAT" || f == "RGHALF")
            return 32.0;

        if (f == "RGBAHALF" || f == "RGFLOAT")
            return 64.0;

        if (f == "RGBAFLOAT")
            return 128.0;

        // Default conservative estimate (RGBA32)
        return 32.0;
    }

    /// <summary>
    /// Estimates VRAM bytes for a 2D texture including mipmap chain (~1.333x when mipCount > 1).
    /// </summary>
    public static long EstimateVramBytes(int width, int height, string formatName, int mipMapCount)
    {
        if (width <= 0 || height <= 0)
            return 0;

        double bpp = GetBitsPerPixel(formatName);
        double baseBytes = (double)width * height * (bpp / 8.0);
        double mipMultiplier = mipMapCount > 1 ? 1.3333333 : 1.0;
        return (long)Math.Ceiling(baseBytes * mipMultiplier);
    }
}
