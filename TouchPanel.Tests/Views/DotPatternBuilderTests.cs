using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Pure grid/threshold/radius math behind the Nothing dot-matrix widget icons (user-requested
/// addition): grid size, threshold edges, coverage→radius mapping, centre-weighted sampling, and
/// thin-stroke retention.
/// </summary>
public sealed class DotPatternBuilderTests
{
    [Fact]
    public void DefaultGrid_IsElevenDotsPerSideInsideTheEllipseBudget()
    {
        Assert.Equal(11, DotPatternBuilder.DefaultGridSize);
        Assert.True(
            DotPatternBuilder.DefaultGridSize * DotPatternBuilder.DefaultGridSize <= 144,
            "the grid must stay inside the 144-ellipse budget");
    }

    [Fact]
    public void DefaultThreshold_IsTwentyEightPercent()
    {
        Assert.Equal(0.28, DotPatternBuilder.DefaultThreshold, precision: 6);
    }

    [Fact]
    public void AllCoveredCells_ProduceAnAllOnPattern()
    {
        var coverage = Enumerable.Repeat(1d, DotPatternBuilder.DefaultGridSize * DotPatternBuilder.DefaultGridSize).ToArray();

        var pattern = DotPatternBuilder.Build(coverage);

        Assert.Equal(DotPatternBuilder.DefaultGridSize * DotPatternBuilder.DefaultGridSize, pattern.Length);
        Assert.All(pattern, Assert.True);
    }

    [Fact]
    public void NoCoveredCells_ProduceAnAllOffPattern()
    {
        var coverage = new double[DotPatternBuilder.DefaultGridSize * DotPatternBuilder.DefaultGridSize];

        var pattern = DotPatternBuilder.Build(coverage);

        Assert.All(pattern, Assert.False);
    }

    [Fact]
    public void CellExactlyAtTheThreshold_IsOn_AndJustBelowIsOff()
    {
        var coverage = new double[4];
        coverage[0] = DotPatternBuilder.DefaultThreshold;
        coverage[1] = DotPatternBuilder.DefaultThreshold - 0.001d;
        coverage[2] = DotPatternBuilder.DefaultThreshold + 0.001d;
        coverage[3] = 0d;

        var pattern = DotPatternBuilder.Build(coverage, gridSize: 2);

        Assert.True(pattern[0]);
        Assert.False(pattern[1]);
        Assert.True(pattern[2]);
        Assert.False(pattern[3]);
    }

    [Theory]
    [InlineData(0d, 0d)]
    [InlineData(0.279d, 0d)]
    [InlineData(0.28d, 0.22d)]
    [InlineData(0.64d, 0.34d)]
    [InlineData(1d, 0.46d)]
    public void DotRadiusRatio_MapsCoverageToTheVisibleRange(double coverage, double expected)
    {
        Assert.Equal(expected, DotPatternBuilder.DotRadiusRatio(coverage), precision: 6);
    }

    [Fact]
    public void DotRadiusRatio_GrowsMonotonicallyAndRejectsNonFiniteInput()
    {
        Assert.Equal(0d, DotPatternBuilder.DotRadiusRatio(double.NaN));
        Assert.Equal(0d, DotPatternBuilder.DotRadiusRatio(double.PositiveInfinity));
        Assert.Equal(0d, DotPatternBuilder.DotRadiusRatio(-1d));

        var previous = 0d;
        for (var coverage = 0d; coverage <= 1d; coverage += 0.01d)
        {
            var ratio = DotPatternBuilder.DotRadiusRatio(coverage);
            Assert.True(ratio >= previous, $"radius fell at coverage {coverage}");
            Assert.InRange(ratio, 0d, DotPatternBuilder.MaxDotRadiusRatio);
            previous = ratio;
        }
    }

    [Fact]
    public void CentreWeightedSampling_FavoursTheMiddleOfTheCell()
    {
        // 6-pixel cells: a vertical hairline through the centre probes should score higher than the
        // same line hugging the cell edge.
        const int pixels = 66;
        const int grid = 11;

        var centreLine = new byte[pixels * pixels];
        var edgeLine = new byte[pixels * pixels];
        for (var y = 0; y < 6; y++)
        {
            centreLine[(y * pixels) + 3] = 255;
            edgeLine[(y * pixels) + 1] = 255;
        }

        var centre = DotPatternBuilder.MeasureCoverage(centreLine, pixels, pixels, grid)[0];
        var edge = DotPatternBuilder.MeasureCoverage(edgeLine, pixels, pixels, grid)[0];

        Assert.True(centre > edge, $"centre coverage {centre} should exceed edge coverage {edge}");
        Assert.True(edge >= DotPatternBuilder.DefaultThreshold, "edge hairline should still be retained");
    }

    [Fact]
    public void OnePixelLineAcrossAnyCellRow_StillDrawsDots()
    {
        const int pixels = 44;
        const int grid = 11;

        for (var row = 0; row < grid; row++)
        {
            var alpha = new byte[pixels * pixels];

            // A one-pixel horizontal line along the top pixel of the first cell in this row.
            var lineY = row * (pixels / grid);
            for (var x = 0; x < 4; x++)
            {
                alpha[(lineY * pixels) + x] = 255;
            }

            var coverage = DotPatternBuilder.MeasureCoverage(alpha, pixels, pixels, grid);
            var pattern = DotPatternBuilder.Build(coverage, grid);

            Assert.True(pattern[row * grid], $"row {row} lost its one-pixel stroke");
            Assert.True(DotPatternBuilder.DotRadiusRatio(coverage[row * grid]) > 0d);
        }
    }

    [Fact]
    public void CoveragePartitionsTheRasterIntoCells()
    {
        const int pixels = 90;
        const int grid = 9;

        // Light exactly the top-left cell (the raster is an exact multiple of the grid).
        var alpha = new byte[pixels * pixels];
        for (var y = 0; y < 10; y++)
        {
            for (var x = 0; x < 10; x++)
            {
                alpha[(y * pixels) + x] = 255;
            }
        }

        var coverage = DotPatternBuilder.MeasureCoverage(alpha, pixels, pixels, grid);
        var pattern = DotPatternBuilder.Build(coverage, grid);

        Assert.Equal(1d, coverage[0]);
        Assert.Equal(0d, coverage[(8 * grid) + 8]);
        Assert.True(pattern[0]);
        Assert.False(pattern[(8 * grid) + 8]);
    }

    [Fact]
    public void CoverageBelowTheThreshold_IsNotDrawn()
    {
        var coverage = new double[4];
        coverage[0] = 0.5d;
        coverage[1] = 0.27d;
        coverage[2] = 0.29d;
        coverage[3] = 0d;

        var pattern = DotPatternBuilder.Build(coverage, gridSize: 2);

        Assert.Equal([true, false, true, false], pattern);
    }

    [Fact]
    public void InvalidCoverageCount_Throws()
    {
        Assert.Throws<ArgumentException>(() => DotPatternBuilder.Build(new double[3], gridSize: 2));
    }
}
