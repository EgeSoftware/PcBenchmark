using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Infrastructure.Data;

internal static class CsvImportConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<HardwareExternalReference>(e =>
        {
            e.Property(x => x.IdentityKey).HasMaxLength(64);
            e.Property(x => x.ProviderProductId).HasMaxLength(80);
            e.Property(x => x.NormalizedBrand).HasMaxLength(100);
            e.Property(x => x.NormalizedModel).HasMaxLength(160);
            e.Property(x => x.SourceUrl).HasMaxLength(1000);
            e.Property(x => x.LastFingerprint).HasMaxLength(64).IsConcurrencyToken();
            e.HasIndex(x => new { x.SourceId, x.IdentityKey }).IsUnique();
            e.HasIndex(x => new { x.SourceId, x.ProviderProductId });
            e.HasOne(x => x.Hardware).WithMany().HasForeignKey(x => x.HardwareId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<HardwarePartNumber>(e =>
        {
            e.Property(x => x.Value).HasMaxLength(200);
            e.Property(x => x.NormalizedValue).HasMaxLength(200);
            e.HasIndex(x => new { x.ExternalReferenceId, x.NormalizedValue }).IsUnique();
            e.HasIndex(x => x.NormalizedValue);
            e.HasOne(x => x.ExternalReference).WithMany(x => x.PartNumbers).HasForeignKey(x => x.ExternalReferenceId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<BenchmarkImportBatch>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(260);
            e.Property(x => x.FileSha256).HasMaxLength(64);
            e.Property(x => x.EncodingName).HasMaxLength(40);
            e.Property(x => x.Delimiter).HasMaxLength(1);
            e.HasIndex(x => new { x.SourceId, x.FileSha256 });
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<BenchmarkResult>(e =>
        {
            e.Property(x => x.IsComparable).HasDefaultValue(true);
            e.HasOne(x => x.ExternalReference).WithMany().HasForeignKey(x => x.ExternalReferenceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ImportBatch).WithMany().HasForeignKey(x => x.ImportBatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ExternalReferenceId, x.ImportBatchId }).IsUnique()
                .HasFilter("[ExternalReferenceId] IS NOT NULL AND [ImportBatchId] IS NOT NULL");
        });
    }
}
