using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Infrastructure.Data;

internal static class HardwareExpansionConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        ConfigureSpec<MotherboardSpecification>(b, "MotherboardSpecification",
            ["MemorySlotCount", "MaximumMemoryGb"], ["M2SlotCount", "SataPortCount"]);
        ConfigureSpec<PowerSupplySpecification>(b, "PowerSupplySpecifications",
            ["RatedPowerWatts", "LengthMm"], ["PcieConnectorCount"]);
        ConfigureSpec<CaseSpecification>(b, "CaseSpecifications",
            ["MaxGpuLengthMm", "MaxCpuCoolerHeightMm", "MaxPsuLengthMm"], ["DriveBays25", "DriveBays35"]);
        ConfigureSpec<CpuCoolerSpecification>(b, "CpuCoolerSpecifications",
            ["HeightMm", "RadiatorSizeMm", "FanSizeMm", "FanCount"], ["NoiseLevelDb"]);
        b.Entity<CpuCoolerSpecification>().Property(x => x.NoiseLevelDb).HasPrecision(6, 2);
        b.Entity<HardwareSpecificationEvidence>(e =>
        {
            e.ToTable("HardwareSpecificationEvidence");
            e.Property(x => x.ProductId).HasMaxLength(120);
            e.Property(x => x.Field).HasMaxLength(80);
            e.Property(x => x.ValueJson).HasMaxLength(4000);
            e.Property(x => x.SourceUrl).HasMaxLength(1000);
            e.Property(x => x.VerificationReference).HasMaxLength(1000);
            e.Property(x => x.IdentityEvidence).HasMaxLength(2000);
            e.HasOne<Hardware>().WithMany().HasForeignKey(x => x.HardwareId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.HardwareId, x.SourceId, x.ProductId, x.Field }).IsUnique();
        });
        b.Entity<HardwareSpecificationProductReference>(e =>
        {
            e.Property(x => x.ProductId).HasMaxLength(120);
            e.Property(x => x.NormalizedBrand).HasMaxLength(100);
            e.Property(x => x.NormalizedModel).HasMaxLength(400);
            e.Property(x => x.Variant).HasMaxLength(200);
            e.HasOne<Hardware>().WithMany().HasForeignKey(x => x.HardwareId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.SourceId, x.ProductId }).IsUnique();
        });
    }
    private static void ConfigureSpec<T>(ModelBuilder b, string table, string[] positive, string[] nonnegative) where T : class
    {
        var e = b.Entity<T>();
        e.HasKey("HardwareId");
        e.HasOne<Hardware>().WithOne(typeof(T) == typeof(MotherboardSpecification) ? "Motherboard" : null).HasForeignKey<T>("HardwareId");
        foreach (var p in typeof(T).GetProperties().Where(p => p.PropertyType == typeof(string)))
            e.Property(p.Name).HasMaxLength(p.Name == "BiosCompatibilityInformation" ? 2000 :
                typeof(T) == typeof(MotherboardSpecification) && p.Name is "Socket" or "MemoryType" or "FormFactor" ? 40 : 100);
        var checks = positive.Select(p => $"([{p}] IS NULL OR [{p}] > 0)")
            .Concat(nonnegative.Select(p => $"([{p}] IS NULL OR [{p}] >= 0)"));
        e.ToTable(table, t => t.HasCheckConstraint("CK_" + table + "_Values", string.Join(" AND ", checks)));
    }
}
