using Core.Common;

namespace Core.Compaction;

public static class Merger
{
    /// <summary>
    /// Merges any number of sorted runs into one. When runs share a key, the newest run wins.
    /// </summary>
    /// <param name="runs">Sorted runs, newest first</param>
    /// <returns>The merged entries, each with the index of the run it came from</returns>
    public static List<(Kvp Entry, int Run)> Merge(IReadOnlyList<IEnumerable<Kvp>> runs, bool keepTombstones)
    {
        var merged = new List<(Kvp Entry, int Run)>();
        var iterators = runs.Select(r => r.GetEnumerator()).ToList();

        try
        {
            // Smallest key first; for equal keys, the newest run first
            var heads = new PriorityQueue<int, (int Key, int Run)>();
            for (var run = 0; run < iterators.Count; run++)
            {
                Advance(run);
            }

            int? lastKey = null;
            while (heads.TryDequeue(out var run, out _))
            {
                var entry = iterators[run].Current;
                var isNewest = entry.Key != lastKey;
                lastKey = entry.Key;

                if (isNewest && (keepTombstones || !entry.IsTombStoned))
                {
                    merged.Add((entry, run));
                }

                Advance(run);
            }

            void Advance(int run)
            {
                if (iterators[run].MoveNext())
                {
                    heads.Enqueue(run, (iterators[run].Current.Key, run));
                }
            }
        }
        finally
        {
            iterators.ForEach(i => i.Dispose()); // closes the input files, so they can be deleted
        }

        return merged;
    }
}
