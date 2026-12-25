using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Core.SSTables;

namespace Core.Engine;

/// <param name="Value">The current value, or null when the key is missing or deleted</param>
/// <param name="Probes">What the search found in each SSTable, newest first</param>
public record LookupResult(string? Value, List<SearchResult> Probes, List<MemTableStep> Steps);
