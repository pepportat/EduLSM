using System.Numerics;
using Core.MemTables.RedBlackTree;

namespace Main.Helpers;

public record NodeSnapshot(int Key, string Value, NodeColor Color, Vector2 Position, bool IsTombstone, int? ParentKey);
