using Core.MemTables.RedBlackTree;
using Core.MemTables.SkipList;
using Core.MemTables.SkipList.VisualizerHelpers;
using Core.MemTables.VisualizerHelpers;

namespace Core.Tests;

public class SkipListTests
{
    /// <summary>
    /// A coin that always lands the same way, so a test knows how tall the nodes are
    /// </summary>
    private class FixedCoin(bool heads) : Random
    {
        public override int Next(int maxValue) => heads ? 0 : 1;
    }

    /// <summary>
    /// Both memtables must give the engine the same answers, including tombstones
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Behaves_like_the_red_black_tree(int seed)
    {
        var random = new Random(seed);
        var tree = new RedBlackTree();
        var list = new SkipList(random: new Random(seed));

        for (var i = 0; i < 2000; i++)
        {
            var key = random.Next(60);
            switch (random.Next(5))
            {
                case 0 or 1:
                    tree.Remove(key);
                    list.Remove(key);
                    break;
                case 2 when random.Next(40) == 0:
                    tree.Clear();
                    list.Clear();
                    break;
                default:
                    tree.Add(key, $"v{i}");
                    list.Add(key, $"v{i}");
                    break;
            }

            var probe = random.Next(65);
            Assert.Equal(tree.Get(probe), list.Get(probe));
            Assert.Equal(tree.Count, list.Count);
            Assert.Equal(tree.GetSorted(), list.GetSorted());
        }
    }

    /// <summary>
    /// After every insert, a level has exactly the nodes that are tall enough for it, in key order
    /// </summary>
    [Fact]
    public void Every_level_links_the_nodes_that_reach_it()
    {
        var recorder = new StepList();
        var list = new SkipList(recorder, new Random(1));
        var random = new Random(2);

        for (var i = 0; i < 200; i++)
        {
            list.Add(random.Next(100), "v");
            var snapshot = (SkipListSnapshot)recorder.Steps.Last().Snapshot;

            Assert.Equal(snapshot.Nodes.OrderBy(n => n.Key), snapshot.Nodes);
            for (var level = 0; level < snapshot.Levels.Count; level++)
            {
                Assert.Equal(snapshot.Nodes.Where(n => n.Height > level).Select(n => n.Key), snapshot.Levels[level]);
            }
        }
    }

    [Fact]
    public void Links_a_new_node_from_the_bottom_up()
    {
        var recorder = new StepList();
        var list = new SkipList(recorder, new FixedCoin(heads: true));

        list.Add(5, "a");

        Assert.Equal(
            [StepKind.InsertStart, StepKind.InsertTraverse, StepKind.ChooseHeight, .. Enumerable.Repeat(StepKind.InsertAttach, SkipList.MaxHeight)],
            recorder.Steps.Select(s => s.Kind));
        Assert.Equal([0, 1, 2, 3, 4], recorder.Steps.Skip(3).Select(s => s.Level!.Value));

        var firstLink = (SkipListSnapshot)recorder.Steps[3].Snapshot;
        Assert.Equal([5], firstLink.Levels[0]);
        Assert.All(firstLink.Levels.Skip(1), Assert.Empty);
    }

    [Fact]
    public void A_search_goes_right_until_the_next_key_is_too_big()
    {
        var recorder = new StepList();
        var list = new SkipList(recorder, new FixedCoin(heads: false));
        list.Add(1, "a");
        list.Add(2, "b");
        list.Add(3, "c");
        recorder.Steps.Clear();

        list.Get(3);

        Assert.Equal(
            ["Begin search for [3]", "L0: 3 > 1 -> Go right", "L0: 3 > 2 -> Go right", "L0: next is 3 -> Stop", "[3] found - value: c"],
            recorder.Steps.Select(s => s.Description));
    }
}
