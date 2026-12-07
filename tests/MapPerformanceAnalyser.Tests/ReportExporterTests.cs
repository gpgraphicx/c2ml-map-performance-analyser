using MapPerformanceAnalyser.Core.Export;
using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Tests;

public sealed class ReportExporterTests
{
    [Fact]
    public void WriteBundle_ProducesValidJsonCsvAndHtmlDashboard()
    {
        var audit = new SceneAuditSnapshot
        {
            SceneName = "WrapWorkX <Test> Track",
            TotalActiveRenderers = 420,
            TotalTriangles = 620_000,
            TotalEstimatedTextureVramBytes = 310L * 1024 * 1024,
            TopMeshes = new[]
            {
                new MeshOffender("PitGarage", "GarageMesh", "Root/PitGarage", 45_000, 32_000, 2, 2, true, true, true, false, true, 10, 0, 20)
            }
        };
        var eval = PerformanceGrader.Evaluate(audit);
        var recorder = new HotspotRecorder { SampleIntervalSeconds = 0.5 };
        recorder.Start(audit.SceneName);
        recorder.TryRecordSample(0.0, 0, 0, 0, 62f, 16.1f, 180f, 420);
        recorder.TryRecordSample(0.6, 50, 0, 80, 44f, 22.7f, 182f, 480);
        var session = recorder.Stop();

        var report = new MapPerformanceReport(
            "1.0.0",
            new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc),
            audit,
            eval,
            new FrameTimeSnapshot(60, 60f, 58f, 17.2f, 44f, 40f, 14f, 23f, 2.1f, 0, 180),
            session,
            Array.Empty<StutterSpikeEvent>());

        string tempDir = Path.Combine(Path.GetTempPath(), "c2ml_mpa_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = ReportExporter.WriteBundle(tempDir, report);

            Assert.True(File.Exists(result.JsonPath));
            Assert.True(File.Exists(result.HtmlPath));
            Assert.NotNull(result.CsvPath);
            Assert.True(File.Exists(result.CsvPath!));

            string json = File.ReadAllText(result.JsonPath);
            string csv = File.ReadAllText(result.CsvPath!);
            string html = File.ReadAllText(result.HtmlPath);

            Assert.Contains("\"sceneName\"", json);
            Assert.Contains("elapsed_s,world_x,world_y,world_z,fps", csv);
            Assert.Contains("WrapWorkX &lt;Test&gt; Track", html);
            Assert.Contains("<svg viewBox=", html);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
