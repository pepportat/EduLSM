namespace Core.MemTables.VisualizerHelpers;

public enum StepKind
{
    SearchStart,
    SearchCompare,
    SearchHit,
    SearchMiss,
    
    InsertStart,
    InsertTraverse,
    InsertAttach,
    InsertDuplicateUpdate,
    
    DeleteStart,
    DeleteTombstone,
    DeleteAlreadyTombstoned,
    DeleteNotFound,
    
    FixupCase,
    Recolor,
    Rotation,
    
    ChooseHeight,
}