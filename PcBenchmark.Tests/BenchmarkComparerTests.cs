using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Tests;

public sealed class BenchmarkComparerTests
{
    [Theory]
    [InlineData(true, 100, 120, 20)]
    [InlineData(false, 100, 80, 25)]
    [InlineData(true, 120, 100, -16.6666666666667)]
    public void CalculatesDirectionAwareDifference(bool higher, decimal leftValue, decimal rightValue, decimal expected)
    {
        var left = Product(1, Measurement(leftValue, higher));
        var right = Product(2, Measurement(rightValue, higher));
        var result = Assert.Single(BenchmarkComparer.Compare(left, right));
        Assert.InRange(result.ImprovementPercent!.Value, expected - .0001m, expected + .0001m);
    }
    [Fact]
    public void DoesNotCompareDifferentSourcesScenariosOrMethodologies()
    {
        foreach (var field in new[] { "source", "scenario", "version", "metric" })
        {
            var a = Measurement(100);
            var b = Measurement(120);
            switch (field) { case "source": b.SourceId = 2; break; case "scenario": b.Scenario = "other"; break;
                case "version": b.MethodologyVersion = "v2"; break; case "metric": b.MetricId = 2; break; }
            Assert.Empty(BenchmarkComparer.Compare(Product(1, a), Product(2, b)));
        }
    }
    [Fact]
    public void UsesLatestMeasurementAndDoesNotDivideByZero()
    {
        var old = Measurement(10); old.MeasuredAt = DateTimeOffset.UtcNow.AddDays(-10);
        var recent = Measurement(100); recent.MeasuredAt = DateTimeOffset.UtcNow.AddDays(-1);
        var result = Assert.Single(BenchmarkComparer.Compare(Product(1, old, recent), Product(2, Measurement(120))));
        Assert.Equal(20m, result.ImprovementPercent);
        Assert.Null(Assert.Single(BenchmarkComparer.Compare(Product(1, Measurement(0)), Product(2, Measurement(100)))).ImprovementPercent);
    }
    [Fact]
    public void RejectsSameProductAndDifferentCategories()
    {
        var a = Product(1, Measurement(100));
        Assert.Empty(BenchmarkComparer.Compare(a, a));
        var b = Product(2, Measurement(100)); b.Kind = HardwareKind.Gpu;
        Assert.Empty(BenchmarkComparer.Compare(a, b));
    }
    [Fact]
    public async Task CompatibilityNeverClaimsARealAssessment()
    {
        var service = new PlannedCompatibilityService();
        Assert.Equal(CompatibilityStatus.NotEvaluated, (await service.AssessAsync(new(null, null, null, null, null), CancellationToken.None)).Status);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.AssessAsync(new(null, null, null, null, null), cancelled.Token));
    }
    internal static Hardware Product(int id, params BenchmarkResult[] measurements)
    {
        foreach (var result in measurements) result.HardwareId = id;
        return new() { Id = id, Model = "Test fixture " + id, Slug = "test-fixture-" + id, Kind = HardwareKind.Cpu, Benchmarks = [.. measurements] };
    }
    internal static BenchmarkResult Measurement(decimal value, bool higher = true) => new()
    {
        SourceId = 1, MetricId = 1, Value = value, SampleCount = 10, Scenario = "test-only", MethodologyVersion = "v1",
        MeasuredAt = DateTimeOffset.UtcNow.AddDays(-1), UpdatedAt = DateTimeOffset.UtcNow,
        Metric = new() { Id = 1, Key = "fixture-score", Name = "Test metric", MeasurementType = "fixture", Unit = "points", HigherIsBetter = higher, HardwareKind = HardwareKind.Cpu }
    };
}
