using SecsMan.Plugins.Sdk;

namespace SecsMan.Plugins.Sample.EAP01;

internal sealed record CollectionEvent(uint Id, string Name, IReadOnlyDictionary<string, XElement> Fields)
{
    public XElement Field(string name) => Fields.TryGetValue(name, out var item)
        ? item : throw new InvalidDataException($"{Name} is missing field {name}.");

    public static CollectionEvent Decode(XElement message, PluginDefinitionSet definitions)
    {
        var body = Items(Body(message), 3);
        Number(body[0]);
        var id = Number(body[1]);
        var reports = Items(body[2]);
        var ceid = definitions.Ceids.SingleOrDefault(ceid => ceid.Value == id && !ceid.Disabled);
        var fields = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var reportIds = new HashSet<uint>();
        foreach (var report in reports)
        {
            var parts = Items(report, 2);
            var reportId = Number(parts[0]);
            if (!reportIds.Add(reportId)) throw new InvalidDataException($"Duplicate report ID {reportId}.");
            var values = Items(parts[1]);
            if (ceid is null) continue;
            var definition = definitions.ReportIds.SingleOrDefault(report => report.Value == reportId);
            if (!ceid.ReportIds.Contains(reportId) || definition is null || definition.Svids.Count != values.Length)
                throw new InvalidDataException($"CEID {id} contains an unexpected report {reportId} or value count.");
            foreach (var (svidId, value) in definition.Svids.Zip(values))
            {
                var name = definitions.Svids.Single(svid => svid.Value == svidId).Name.Trim();
                if (!fields.TryAdd(name, value))
                    throw new InvalidDataException($"CEID {id} contains ambiguous field {name}.");
            }
        }
        return new CollectionEvent(id, ceid?.EventName ?? $"CEID {id}", fields);
    }
}
