using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Infrastructure.Services;

public sealed class PcBuildService(IHardwareCatalog catalog, ICompatibilityService compatibility) : IPcBuildService
{
    public async Task<PcBuildResult> ValidateAsync(PcBuildState state, CancellationToken cancellationToken)
    {
        if (!state.HasValidShape()) throw new ArgumentException("Invalid build state.", nameof(state));
        var hardware = (await catalog.ResolveBuilderAsync(state.AllIds().Distinct().ToArray(), cancellationToken)).ToDictionary(h => h.Id);
        var issues = new List<PcBuildIssue>();
        var items = new List<PcBuildItem>();
        Hardware? Resolve(string slot, int? id)
        {
            if (id == null) return null;
            if (!hardware.TryGetValue(id.Value, out var h) || !h.IsPublished || h.Kind != PcBuildSlots.Supported[slot])
            { issues.Add(new("BuildInvalidItem", slot)); return null; }
            items.Add(new(slot, h.Id, HardwareContent.DisplayName(h.Brand.Name, h.Model), $"hardware/{slot}/{h.Slug}"));
            return h;
        }
        var cpu = Resolve("cpu", state.Cpu); var gpu = Resolve("gpu", state.Gpu);
        var ram = state.Ram.Select(id => Resolve("ram", id)).OfType<Hardware>().ToArray();
        var ssd = state.Ssd.Select(id => Resolve("ssd", id)).OfType<Hardware>().ToArray();
        var hdd = state.Hdd.Select(id => Resolve("hdd", id)).OfType<Hardware>().ToArray();
        // Catalogs for these components do not exist yet. Never accept arbitrary IDs for them.
        foreach (var (slot, id) in new[] { ("motherboard", state.Motherboard), ("psu", state.Psu), ("case", state.Case), ("cooler", state.Cooler) })
            if (id.HasValue) issues.Add(new("BuildUnavailableSlot", slot));
        var clean = new PcBuildState { Cpu = cpu?.Id, Gpu = gpu?.Id, Ram = ram.Select(h => h.Id).ToArray(),
            Ssd = ssd.Select(h => h.Id).ToArray(), Hdd = hdd.Select(h => h.Id).ToArray() };
        var selection = new BuildSelection(cpu, gpu, ram.FirstOrDefault(), ssd.FirstOrDefault(), null)
        { Rams = ram, Ssds = ssd, Hdds = hdd };
        // Legacy nullable specification columns have no field-verification proof. They are not compatibility facts.
        var assessment = await compatibility.AssessAsync(selection, cancellationToken);
        var missing = new[] { "cpu", "gpu", "motherboard", "ram", "psu", "case", "cooler" }
            .Where(slot => !items.Any(i => i.Slot == slot)).ToList();
        if (ssd.Length + hdd.Length == 0) missing.Add("storage");
        return new(clean, items, issues.Distinct().ToArray(), assessment, missing);
    }
}
