using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Tests;

public sealed class TextureVramEstimatorTests
{
    [Theory]
    [InlineData(512, true)]
    [InlineData(1024, true)]
    [InlineData(2048, true)]
    [InlineData(1000, false)]
    [InlineData(0, false)]
    public void IsPowerOfTwo_IdentifiesPotDimensions(int dim, bool expected)
    {
        Assert.Equal(expected, TextureVramEstimator.IsPowerOfTwo(dim));
    }

    [Fact]
    public void EstimateVramBytes_ComputesBc7AndRgba32Accurately()
    {
        // 1024x1024 BC7 = 8 bpp = 1 MiB base; with mipmaps ~1.333 MiB
        long bc7NoMip = TextureVramEstimator.EstimateVramBytes(1024, 1024, "BC7", 1);
        long bc7WithMip = TextureVramEstimator.EstimateVramBytes(1024, 1024, "BC7", 11);
        long rgba32NoMip = TextureVramEstimator.EstimateVramBytes(1024, 1024, "RGBA32", 1);

        Assert.Equal(1024 * 1024, bc7NoMip);
        Assert.InRange(bc7WithMip, 1_398_000, 1_399_000);
        Assert.Equal(4 * 1024 * 1024, rgba32NoMip);
    }

    [Fact]
    public void FormatClassification_DetectsCompressedAndOversized()
    {
        Assert.True(TextureVramEstimator.IsCompressedFormat("BC7"));
        Assert.True(TextureVramEstimator.IsCompressedFormat("DXT5"));
        Assert.False(TextureVramEstimator.IsCompressedFormat("RGBA32"));
        Assert.True(TextureVramEstimator.IsOversized(4096, 4096));
        Assert.False(TextureVramEstimator.IsOversized(2048, 1024));
    }
}
