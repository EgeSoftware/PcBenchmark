using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Infrastructure.Data;

public sealed class PcBenchmarkDbContext(DbContextOptions<PcBenchmarkDbContext> options) : DbContext(options)
{
    public DbSet<Hardware> Hardware => Set<Hardware>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Manufacturer> Manufacturers => Set<Manufacturer>();
    public DbSet<BenchmarkSource> BenchmarkSources => Set<BenchmarkSource>();
    public DbSet<BenchmarkMetric> BenchmarkMetrics => Set<BenchmarkMetric>();
    public DbSet<BenchmarkResult> BenchmarkResults => Set<BenchmarkResult>();
    public DbSet<PopularComparison> PopularComparisons => Set<PopularComparison>();
    public DbSet<HardwareExternalReference> HardwareExternalReferences => Set<HardwareExternalReference>();
    public DbSet<HardwarePartNumber> HardwarePartNumbers => Set<HardwarePartNumber>();
    public DbSet<BenchmarkImportBatch> BenchmarkImportBatches => Set<BenchmarkImportBatch>();
    public DbSet<SpecificationDataSource> SpecificationDataSources => Set<SpecificationDataSource>();
    public DbSet<StorageFieldObservation> StorageFieldObservations => Set<StorageFieldObservation>();
    public DbSet<HddSpecification> HddSpecifications => Set<HddSpecification>();
    public DbSet<UsbSpecification> UsbSpecifications => Set<UsbSpecification>();
    public DbSet<MotherboardSpecification> MotherboardSpecifications => Set<MotherboardSpecification>();
    public DbSet<PowerSupplySpecification> PowerSupplySpecifications => Set<PowerSupplySpecification>();
    public DbSet<CaseSpecification> CaseSpecifications => Set<CaseSpecification>();
    public DbSet<CpuCoolerSpecification> CpuCoolerSpecifications => Set<CpuCoolerSpecification>();
    public DbSet<HardwareSpecificationEvidence> HardwareSpecificationEvidence => Set<HardwareSpecificationEvidence>();
    public DbSet<HardwareSpecificationProductReference> HardwareSpecificationProductReferences => Set<HardwareSpecificationProductReference>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Brand>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Brand>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Manufacturer>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Manufacturer>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Hardware>(e =>
        {
            e.Property(x => x.Model).HasMaxLength(160);
            e.Property(x => x.Slug).HasMaxLength(180);
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.Kind, x.IsPublished, x.Model });
            e.HasOne(x => x.Brand).WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Manufacturer).WithMany().HasForeignKey(x => x.ManufacturerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cpu).WithOne().HasForeignKey<CpuSpecification>(x => x.HardwareId);
            e.HasOne(x => x.Gpu).WithOne().HasForeignKey<GpuSpecification>(x => x.HardwareId);
            e.HasOne(x => x.Ram).WithOne().HasForeignKey<RamSpecification>(x => x.HardwareId);
            e.HasOne(x => x.Ssd).WithOne().HasForeignKey<SsdSpecification>(x => x.HardwareId);
            e.HasOne(x => x.Motherboard).WithOne().HasForeignKey<MotherboardSpecification>(x => x.HardwareId);
            e.HasMany(x => x.Benchmarks).WithOne().HasForeignKey(x => x.HardwareId);
            e.HasMany(x => x.Translations).WithOne().HasForeignKey(x => x.HardwareId);
        });
        b.Entity<HardwareTranslation>(e =>
        {
            e.HasKey(x => new { x.HardwareId, x.Culture });
            e.Property(x => x.Culture).HasMaxLength(5);
            e.Property(x => x.Description).HasMaxLength(2000);
        });
        b.Entity<CpuSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.Property(x => x.BaseClockGhz).HasPrecision(6, 3);
            e.Property(x => x.BoostClockGhz).HasPrecision(6, 3);
            e.Property(x => x.Socket).HasMaxLength(40);
            e.ToTable("CpuSpecifications", t => t.HasCheckConstraint("CK_Cpu_Positive", "([Cores] IS NULL OR [Cores] > 0) AND ([Threads] IS NULL OR [Threads] > 0) AND ([PowerWatts] IS NULL OR [PowerWatts] > 0) AND ([BaseClockGhz] IS NULL OR [BaseClockGhz] > 0) AND ([BoostClockGhz] IS NULL OR [BoostClockGhz] > 0)"));
        });
        b.Entity<GpuSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.Property(x => x.MemoryType).HasMaxLength(40);
            e.ToTable("GpuSpecifications", t => t.HasCheckConstraint("CK_Gpu_Positive", "([VramGb] IS NULL OR [VramGb] > 0) AND ([MemoryBusBits] IS NULL OR [MemoryBusBits] > 0) AND ([PowerWatts] IS NULL OR [PowerWatts] > 0)"));
        });
        b.Entity<RamSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.Property(x => x.MemoryType).HasMaxLength(40);
            e.ToTable("RamSpecifications", t => t.HasCheckConstraint("CK_Ram_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([SpeedMtPerSecond] IS NULL OR [SpeedMtPerSecond] > 0) AND ([ModuleCount] IS NULL OR [ModuleCount] > 0)"));
        });
        b.Entity<SsdSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.Property(x => x.Interface).HasMaxLength(40);
            e.Property(x => x.FormFactor).HasMaxLength(40);
            e.ToTable("SsdSpecifications", t => t.HasCheckConstraint("CK_Ssd_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)"));
        });
        b.Entity<MotherboardSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.Property(x => x.Socket).HasMaxLength(40);
            e.Property(x => x.MemoryType).HasMaxLength(40);
            e.Property(x => x.FormFactor).HasMaxLength(40);
        });
        b.Entity<BenchmarkSource>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.ReferenceUrl).HasMaxLength(1000);
            e.HasIndex(x => x.Name).IsUnique();
        });
        b.Entity<BenchmarkMetric>(e =>
        {
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.MeasurementType).HasMaxLength(80);
            e.Property(x => x.Unit).HasMaxLength(30);
            e.Property(x => x.HardwareKind).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.Key).IsUnique();
        });
        b.Entity<BenchmarkResult>(e =>
        {
            e.Property(x => x.Value).HasPrecision(18, 4);
            e.Property(x => x.Scenario).HasMaxLength(160);
            e.Property(x => x.MethodologyVersion).HasMaxLength(80);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Metric).WithMany().HasForeignKey(x => x.MetricId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.HardwareId, x.SourceId, x.MetricId, x.Scenario, x.MethodologyVersion, x.MeasuredAt }).IsUnique();
            e.ToTable("BenchmarkResults", t => t.HasCheckConstraint("CK_Benchmark_ValidMeasurement", "[Value] >= 0 AND ([SampleCount] IS NULL OR [SampleCount] > 0) AND ([Rank] IS NULL OR [Rank] > 0)"));
        });
        b.Entity<PopularComparison>(e =>
        {
            e.HasOne(x => x.Left).WithMany().HasForeignKey(x => x.LeftHardwareId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Right).WithMany().HasForeignKey(x => x.RightHardwareId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.LeftHardwareId, x.RightHardwareId }).IsUnique();
            e.HasIndex(x => new { x.IsPublished, x.SortOrder });
            e.ToTable("PopularComparisons", t => t.HasCheckConstraint("CK_Comparison_DifferentHardware", "[LeftHardwareId] <> [RightHardwareId]"));
        });
        CsvImportConfiguration.Configure(b);
        StorageEvidenceConfiguration.Configure(b);
        HardwareExpansionConfiguration.Configure(b);
    }
}
