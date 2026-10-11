using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Infrastructure.Services;

public sealed class PcBuildService(IHardwareCatalog catalog, ICompatibilityService compatibility,
    ICompatibilityFactsProvider? factsProvider = null) : IPcBuildService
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
        var board = Resolve("motherboard", state.Motherboard); var psu = Resolve("psu", state.Psu);
        var enclosure = Resolve("case", state.Case); var cooler = Resolve("cooler", state.Cooler);
        var clean = new PcBuildState { Cpu = cpu?.Id, Gpu = gpu?.Id, Ram = ram.Select(h => h.Id).ToArray(),
            Ssd = ssd.Select(h => h.Id).ToArray(), Hdd = hdd.Select(h => h.Id).ToArray(),
            Motherboard = board?.Id, Psu = psu?.Id, Case = enclosure?.Id, Cooler = cooler?.Id };
        var selection = new BuildSelection(cpu, gpu, ram.FirstOrDefault(), ssd.FirstOrDefault(), board)
        { Rams = ram, Ssds = ssd, Hdds = hdd, PowerSupply = psu, Case = enclosure, CpuCooler = cooler };
        if (factsProvider != null) selection = selection with { Facts = await factsProvider.ResolveAsync(selection, cancellationToken) };
        // Legacy nullable specification columns have no field-verification proof. They are not compatibility facts.
        var assessment = await compatibility.AssessAsync(selection, cancellationToken);
        var missing = new[] { "cpu", "gpu", "motherboard", "ram", "psu", "case", "cooler" }
            .Where(slot => !items.Any(i => i.Slot == slot)).ToList();
        if (ssd.Length + hdd.Length == 0) missing.Add("storage");
        return new(clean, items, issues.Distinct().ToArray(), assessment, missing);
    }
}
