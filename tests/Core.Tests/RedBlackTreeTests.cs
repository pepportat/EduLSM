using Core.MemTables.RedBlackTree;
using Core.MemTables.RedBlackTree.VisualizerHelpers;

namespace Core.Tests;

public class RedBlackTreeTests
{
    private class Recorder : ITreeTrace
    {
        public List<MemTableStep> Steps { get; } = [];

        public void OnStep(MemTableStep step) => Steps.Add(step);
    }

    [Fact]
    public void Reports_the_steps_of_an_insert_in_order()
    {
        var recorder = new Recorder();
        var tree = new RedBlackTree(recorder);
        tree.Add(1, "a");
        tree.Add(2, "b");
        recorder.Steps.Clear();

        tree.Add(3, "c");

        Assert.Equal(
            [
                StepKind.InsertStart, StepKind.InsertTraverse, StepKind.InsertTraverse, StepKind.InsertAttach,
                StepKind.FixupCase, StepKind.Recolor, StepKind.Recolor, StepKind.Rotation, StepKind.Recolor
            ],
            recorder.Steps.Select(s => s.Kind));
    }

    /// <summary>
    /// The screen replays old steps, so a later change to the tree must not show up in them
    /// </summary>
    [Fact]
    public void A_step_keeps_the_tree_as_it_was()
    {
        var recorder = new Recorder();
        var tree = new RedBlackTree(recorder);
        tree.Add(1, "a");
        tree.Add(2, "b");
        var before = recorder.Steps.Last().Tree;

        tree.Add(3, "c");
        var after = recorder.Steps.Last().Tree;

        Assert.Equal(
            [
                new TreeNode(1, "a", NodeColor.Black, false, null, 0),
                new TreeNode(2, "b", NodeColor.Red, false, 1, 1)
            ],
            before);
        Assert.Equal(
            [
                new TreeNode(1, "a", NodeColor.Red, false, 2, 1),
                new TreeNode(2, "b", NodeColor.Black, false, null, 0),
                new TreeNode(3, "c", NodeColor.Red, false, 2, 1)
            ],
            after);
    }

    [Fact]
    public void Works_the_same_with_nobody_watching()
    {
        var watched = new RedBlackTree(new Recorder());
        var unwatched = new RedBlackTree();
        var random = new Random(1);

        for (var i = 0; i < 500; i++)
        {
            var key = random.Next(100);
            if (random.Next(3) == 0)
            {
                watched.Remove(key);
                unwatched.Remove(key);
            }
            else
            {
                watched.Add(key, $"v{i}");
                unwatched.Add(key, $"v{i}");
            }
        }

        Assert.Equal(watched.GetSorted(), unwatched.GetSorted());
        Assert.Equal(watched.Count, unwatched.Count);
    }
}
