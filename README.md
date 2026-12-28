# EduLSM

A desktop app that shows how an LSM tree works inside. You insert, delete and search for keys, and it draws what happens at each step, from the memtable down to the files on disk.

The storage engine is real, just small. It writes actual SSTable files and a write-ahead log, so your keys are still there after a restart.

![Inserting key 15 into the red-black tree](docs/memtable.png)

*Inserting 15 into a red-black tree memtable. The steps are on the left, and you can play them or click through one by one.*

![Searching for key 41 in the SSTables](docs/sstables.png)

*Searching for 41. The bloom filter rules out two of the three tables, and in the one left the sparse index shows where to start reading.*

## Running it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/Main
```

A start screen asks for the memtable type, its size and the data folder. To skip it, pass at least one option. The others keep their defaults:

```
dotnet run --project src/Main -- --memtable SkipList --max-count 15
```

| Option | Default | |
| --- | --- | --- |
| `--memtable` | `RedBlackTree` | `RedBlackTree` or `SkipList` |
| `--max-count` | `10` | Keys the memtable holds before it has to be flushed, 10 to 20 |
| `--data-path` | your local app data folder | Files go in an `EduLSM` folder inside it |

## Using it

Type a number, then press Enter to insert it, R to delete it or S to search for it. Values are random words. Tab switches between the memtable and the SSTables.

1. Every insert and delete goes to the write-ahead log first, then to the memtable.
2. When the memtable is full, **Flush** writes it to tier 1 as a sorted SSTable and clears the log.
3. When a tier has three tables, **Compact** merges them into one table in the next tier. Tier 3 is the last one and is never compacted.

Flush and Compact are buttons, so nothing runs in the background while you are looking at something else.

Deleting a key writes a tombstone. If an SSTable has an older value for that key, it stays on disk until a compaction removes it.

## Code

- `src/Core` is the engine: memtables, write-ahead log, SSTables and compaction. It has no UI code.
- `src/Main` is the app, drawn with [raylib](https://www.raylib.com/) through [Raylib-cs](https://github.com/raylib-cs/raylib-cs).
- `tests/Core.Tests` has the engine tests. Run them with `dotnet test`.

`publish-all.ps1` builds single-file executables for Windows, Linux and macOS.
