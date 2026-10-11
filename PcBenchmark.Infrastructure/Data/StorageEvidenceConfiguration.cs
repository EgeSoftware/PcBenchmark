using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Infrastructure.Data;

internal static class StorageEvidenceConfiguration
{
    internal static void Configure(ModelBuilder b)
    {
        b.Entity<HddSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.HasOne<Hardware>().WithOne().HasForeignKey<HddSpecification>(x => x.HardwareId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ConnectionBus).HasMaxLength(40); e.Property(x => x.FormFactor).HasMaxLength(40);
            e.Property(x => x.RecordingTechnology).HasMaxLength(40);
            e.ToTable("HddSpecifications", t => t.HasCheckConstraint("CK_Hdd_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([Rpm] IS NULL OR [Rpm] > 0) AND ([CacheMb] IS NULL OR [CacheMb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)"));
        });
        b.Entity<UsbSpecification>(e =>
        {
            e.HasKey(x => x.HardwareId);
            e.HasOne<Hardware>().WithOne().HasForeignKey<UsbSpecification>(x => x.HardwareId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UsbStandard).HasMaxLength(40); e.Property(x => x.UsbStandardOriginal).HasMaxLength(100);
            e.Property(x => x.Connector).HasMaxLength(40); e.Property(x => x.DeviceClass).HasMaxLength(40);
            e.ToTable("UsbSpecifications", t => t.HasCheckConstraint("CK_Usb_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)"));
        });
        b.Entity<SpecificationDataSource>(e =>
        {
            e.ToTable("SpecificationDataSources"); e.HasIndex(x => new { x.Key, x.DatasetSha256 }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(100); e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.SourceUrl).HasMaxLength(1000); e.Property(x => x.License).HasMaxLength(100);
            e.Property(x => x.LicenseUrl).HasMaxLength(1000); e.Property(x => x.Revision).HasMaxLength(100);
            e.Property(x => x.DatasetSha256).HasMaxLength(64); e.Property(x => x.Attribution).HasMaxLength(2000);
            e.Property(x => x.Changes).HasMaxLength(2000); e.Property(x => x.PermissionReference).HasMaxLength(1000);
            e.ToTable(t => t.HasCheckConstraint("CK_SpecificationSource_Permission", "[ImportAllowed] = 0 OR ([CommercialReuseVerified] = 1 AND [UpstreamRightsVerified] = 1 AND [PermissionReference] IS NOT NULL AND [RightsReviewedAt] IS NOT NULL)"));
        });
        b.Entity<StorageFieldObservation>(e =>
        {
            e.ToTable("StorageFieldObservations");
            e.Property(x => x.ProductId).HasMaxLength(120); e.Property(x => x.Field).HasConversion<string>().HasMaxLength(50);
            e.Property(x => x.Value).HasMaxLength(200); e.Property(x => x.Unit).HasMaxLength(20);
            e.Property(x => x.SourceUrl).HasMaxLength(1000); e.Property(x => x.VerificationReference).HasMaxLength(1000);
            e.Property(x => x.IdentityEvidence).HasMaxLength(2000);
            e.HasOne<Hardware>().WithMany().HasForeignKey(x => x.HardwareId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.HardwareId, x.SourceId, x.ProductId, x.Field }).IsUnique();
            e.HasIndex(x => new { x.HardwareId, x.Field, x.Verified });
        });
    }
}
