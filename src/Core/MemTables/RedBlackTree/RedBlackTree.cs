using Core.Common;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Core.MemTables.VisualizerHelpers;

namespace Core.MemTables.RedBlackTree;

public class RedBlackTree : IMemTable
{
    private readonly IMemTableTrace? _trace;
    private readonly RedBlackNode _nil;
    private RedBlackNode _root;

    public int Count { get; private set; }

    /// <param name="trace">Told about every step, or null when nobody is watching</param>
    public RedBlackTree(IMemTableTrace? trace = null)
    {
        _trace = trace;
        _nil = RedBlackNode.CreateNil();
        _nil.Left =  _nil;
        _nil.Right = _nil;
        _nil.Parent = _nil;
        
        _root = _nil;
    }
    
    private bool IsNil(RedBlackNode node) => node == _nil;
    
    public void Add(int key, string value)
    {
        _trace?.OnStep(new MemTableStep(StepKind.InsertStart, $"Begin insert for [{key}]", null, Snapshot()));

        AddInternal(key, value);
    }
    
    public void Remove(int key)
    {
        _trace?.OnStep(new MemTableStep(StepKind.DeleteStart, $"Begin remove for [{key}]", null, Snapshot()));

        var searchNode = FindNode(key);

        //key not found
        if (IsNil(searchNode))
        {
            _trace?.OnStep(new MemTableStep(StepKind.DeleteNotFound, $"[{key}] not in the memtable", null, Snapshot()));
            _trace?.OnStep(new MemTableStep(StepKind.InsertStart, $"Begin insert for [{key}]", null, Snapshot()));
            AddInternal(key, "", true);
            return;
        }

        //already deleted
        if (searchNode.IsTombstone)
        {
            _trace?.OnStep(new MemTableStep(StepKind.DeleteAlreadyTombstoned, $"[{key}] already tombstoned", searchNode.Key, Snapshot()));
            return;
        }
        
        //mark as tombstone
        searchNode.IsTombstone = true;
        searchNode.Value = "";
        _trace?.OnStep(new MemTableStep(StepKind.DeleteTombstone, $"Mark [{key}] as tombstone", searchNode.Key, Snapshot()));
    }

    public Kvp? Get(int key)
    {
        _trace?.OnStep(new MemTableStep(StepKind.SearchStart, $"Begin search for [{key}]", null, Snapshot()));
        
        var sNode = FindNode(key);

        if (IsNil(sNode))
        {
            _trace?.OnStep(new MemTableStep(StepKind.SearchMiss, $"[{key}] not in the memtable", null, Snapshot()));
            return null;
        }
        
        if (!sNode.IsTombstone)
        {
            _trace?.OnStep(new MemTableStep(StepKind.SearchHit, $"[{key}] found - value: {sNode.Value}", sNode.Key, Snapshot()));
            return ToKvp(sNode);
        }

        _trace?.OnStep(new MemTableStep(StepKind.SearchHit, $"[{key}] found as tombstone - value: {sNode.Value}", sNode.Key, Snapshot()));
        return ToKvp(sNode);
    }

    private static Kvp ToKvp(RedBlackNode node) => new(node.Key, node.Value, node.IsTombstone);

    public IEnumerable<Kvp> GetSorted()
    {
        var sortedList = new List<Kvp>(capacity: Count);

        InOrder(_root, sortedList);

        return sortedList;
    }

    /// <summary>
    /// Copies the tree's shape, in key order
    /// </summary>
    private TreeSnapshot Snapshot()
    {
        var nodes = new List<TreeNode>(Count);
        Visit(_root, 0);
        return new TreeSnapshot(nodes);

        void Visit(RedBlackNode node, int depth)
        {
            if (IsNil(node)) return;

            Visit(node.Left, depth + 1);
            nodes.Add(new TreeNode(node.Key, node.Value, node.Color, node.IsTombstone,
                IsNil(node.Parent) ? null : node.Parent.Key, depth));
            Visit(node.Right, depth + 1);
        }
    }

    public void Clear()
    {
        Count = 0;
        _root = _nil;
    }

    private void AddInternal(int key, string value, bool tombstone = false)
    {
        var searchNode = _root;
        var parent = _nil;
        
        while (!IsNil(searchNode))
        {
            var comparison = key.CompareTo(searchNode.Key);

            if (comparison == 0)
            {
                //Was deleted previously, so we need to update the item
                if (searchNode.IsTombstone)
                {
                    searchNode.IsTombstone = false;
                    searchNode.Value = value;
                    _trace?.OnStep(new MemTableStep(StepKind.InsertDuplicateUpdate, $"[{key}] tombstone cleared", key, Snapshot()));
                }
                else
                {
                    searchNode.Value = value;
                    _trace?.OnStep(new MemTableStep(StepKind.InsertDuplicateUpdate, $"[{key}] updated in place", key, Snapshot()));
                }
                
                return;
            }

            parent = searchNode;
            if (comparison > 0)
            {
                _trace?.OnStep(new MemTableStep(StepKind.InsertTraverse, $"{key} > {searchNode.Key} -> Go right", searchNode.Key, Snapshot()));
                searchNode = searchNode.Right;
            }
            else
            {
                _trace?.OnStep(new MemTableStep(StepKind.InsertTraverse, $"{key} < {searchNode.Key} -> Go left", searchNode.Key, Snapshot()));
                searchNode = searchNode.Left;
            }
        }

        var newNode = new RedBlackNode
        (
            left: _nil,
            right: _nil,
            parent: parent,
            color: NodeColor.Red,
            key: key,
            value: value,
            isTombstone: tombstone
        );

        //First insert
        if (IsNil(parent))
        {
            _root = newNode;
            _trace?.OnStep(new MemTableStep(StepKind.InsertAttach, $"Attach [{key}] to root", key, Snapshot()));
        }
        else if (key.CompareTo(parent.Key) < 0)
        {
            parent.Left = newNode;
            _trace?.OnStep(new MemTableStep(StepKind.InsertAttach, $"Attach [{key}] to left of [{parent.Key}]", key, Snapshot()));
        }
        else
        {
            parent.Right = newNode;
            _trace?.OnStep(new MemTableStep(StepKind.InsertAttach, $"Attach [{key}] to right of [{parent.Key}]", key, Snapshot()));
        }
        
        InsertFixup(newNode);
        Count++;
    }
    
    private void InOrder(RedBlackNode node, List<Kvp> list)
    {
        if (IsNil(node))
        {
            return;
        }
        
        InOrder(node.Left, list);
        
        list.Add(ToKvp(node));
        
        InOrder(node.Right, list);
    }

    private void InsertFixup(RedBlackNode node)
    {
        while (node.Parent.Color == NodeColor.Red)
        {
            bool pLeft = node.Parent == node.Parent.Parent.Left;
            var uncle  = pLeft ? node.Parent.Parent.Right : node.Parent.Parent.Left;
            
            if (uncle.Color == NodeColor.Red) //Case 1: uncle is RED
            {
                _trace?.OnStep(new MemTableStep(StepKind.FixupCase, $"Case 1{(pLeft ? "" : "m")}: Uncle RED — recolour parent/uncle BLACK, grandparent RED", node.Parent.Parent.Key, Snapshot()));
                
                node.Parent.Color = NodeColor.Black;
                _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor parent [{node.Parent.Key}]:->BLACK", node.Parent.Key, Snapshot()));
                
                uncle.Color = NodeColor.Black;
                _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor uncle [{uncle.Key}]:->BLACK", uncle.Key, Snapshot()));
                
                node.Parent.Parent.Color = NodeColor.Red;
                _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor grandparent [{node.Parent.Parent.Key}]:->RED", node.Parent.Parent.Key, Snapshot()));
                
                node = node.Parent.Parent;
            }
            else //Case 2: uncle is BLACK
            {
                if (pLeft) // Case: Parent is the left child
                {
                    if (node == node.Parent.Right)
                    {
                        node = node.Parent;
                        _trace?.OnStep(new MemTableStep(StepKind.FixupCase, $"Case 2a: node is right child — left-rotate parent [{node.Key}]", node.Key, Snapshot()));
                        RotateLeft(node);
                    }
                    
                    _trace?.OnStep(new MemTableStep(StepKind.FixupCase, $"Case 3a: Left-line — recolour + right-rotate grandparent [{node.Parent.Parent.Key}]", node.Parent.Parent.Key, Snapshot()));
                    
                    
                    
                    node.Parent.Color = NodeColor.Black;
                    _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor parent [{node.Parent.Key}]:->BLACK", node.Parent.Key, Snapshot()));
                    
                    node.Parent.Parent.Color = NodeColor.Red;
                    _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor grandparent [{node.Parent.Parent.Key}]:->RED", node.Parent.Parent.Key, Snapshot()));
                    
                    RotateRight(node.Parent.Parent);
                }
                else // Case: Parent is the right child
                {
                    if (node == node.Parent.Left)
                    {
                        node = node.Parent;
                        _trace?.OnStep(new MemTableStep(StepKind.FixupCase, $"Case 2b: node is left child — right-rotate parent [{node.Key}]", node.Key, Snapshot()));
                        RotateRight(node);
                    }
                    
                    _trace?.OnStep(new MemTableStep(StepKind.FixupCase, $"Case 3b: Right-line — recolour + left-rotate grandparent [{node.Parent.Parent.Key}]", node.Parent.Parent.Key, Snapshot()));
                    
                    node.Parent.Color = NodeColor.Black;
                    _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor parent [{node.Parent.Key}]:->BLACK", node.Parent.Key, Snapshot()));
                    
                    node.Parent.Parent.Color = NodeColor.Red;
                    _trace?.OnStep(new MemTableStep(StepKind.Recolor, $"Recolor grandparent [{node.Parent.Parent.Key}]:->RED", node.Parent.Parent.Key, Snapshot()));
                    
                    RotateLeft(node.Parent.Parent);
                }
            }
        }
        _root.Color = NodeColor.Black;
        _trace?.OnStep(new MemTableStep(StepKind.Recolor, "Recolor root:-> BLACK", _root.Key, Snapshot()));
    }
    
    private void RotateLeft(RedBlackNode node)
    {
        var right = node.Right;
        node.Right = right.Left;
        if (!IsNil(right.Left)) right.Left.Parent = node;
        right.Parent = node.Parent;
        if (IsNil(node.Parent))
        {
            _root = right;
        }
        else if (node == node.Parent.Left)
        {
            node.Parent.Left = right;
        }
        else
        {
            node.Parent.Right = right;
        }

        right.Left = node;
        node.Parent = right;
        _trace?.OnStep(new MemTableStep(StepKind.Rotation, $"LEFT-ROTATE on [{node.Key}]", node.Key, Snapshot()));
    }

    private void RotateRight(RedBlackNode node)
    {
        var left = node.Left;
        node.Left = left.Right;
        if (!IsNil(left.Right))
        {
            left.Right.Parent = node;
        }

        left.Parent = node.Parent;
        if (IsNil(node.Parent))
        {
            _root = left;
        }
        else if (node == node.Parent.Right)
        {
            node.Parent.Right = left;
        }
        else
        {
            node.Parent.Left = left;
        }

        left.Right = node;
        node.Parent = left;
        _trace?.OnStep(new MemTableStep(StepKind.Rotation, $"RIGHT-ROTATE on [{node.Key}]", node.Key, Snapshot()));
    }
    
    private RedBlackNode FindNode(int key)
    {
        var searchNode = _root;
        while (!IsNil(searchNode))
        {
            var comparison = key.CompareTo(searchNode.Key);

            if (comparison == 0)
            {
                return searchNode;
            }

            if (comparison < 0)
            {
                _trace?.OnStep(new MemTableStep(StepKind.SearchCompare, $"{key} < {searchNode.Key} -> Go left", searchNode.Key, Snapshot()));
                searchNode = searchNode.Left;
            }
            else
            {
                _trace?.OnStep(new MemTableStep(StepKind.SearchCompare, $"{key} > {searchNode.Key} -> Go right", searchNode.Key, Snapshot()));
                searchNode = searchNode.Right;
            }
        }

        return _nil;
    }
}