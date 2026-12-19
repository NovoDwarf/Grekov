using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Grekov.Abstractions.Definitions.Attributes;

namespace Grekov.Tests.Shared.Definitions;

public sealed class DatabaseSampleDef : Def
{
    [DefField]
    public DefRef<DatabaseSampleDef> Related { get; set; }

    [DefField]
    public DefRef<DatabaseSampleDef>? OptionalRelated { get; set; }

    [DefField]
    public SampleSettings? Settings { get; set; }

    [DefField]
    public List<SampleSettings> Parts { get; set; } = [];

    [DefField]
    public List<int> Numbers { get; set; } = [];

    [DefField]
    public List<DefRef<DatabaseSampleDef>> References { get; set; } = [];

    public sealed class SampleSettings
    {
        [DefField]
        public int Value { get; set; }
    }
}
