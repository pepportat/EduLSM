using Core.SSTables.Structure;

namespace Core.Engine;

/// <param name="Inputs">The merged tables, newest first. Their files are already deleted.</param>
/// <param name="KeySources">For each key in the output, the input file its value came from</param>
public record CompactionResult(List<SsTable> Inputs, string OutputFileName, Dictionary<int, string> KeySources);
