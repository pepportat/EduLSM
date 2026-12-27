using System.Numerics;
using Core.Compaction;
using Core.Engine;
using Core.SSTables.Structure;
using Main.Components;
using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.CameraHelpers;
using static Main.Helpers.CustomGridHelper;
using static Raylib_cs.Raylib;
using static Main.Components.CardSegment;

namespace Main.Screens;

public class SsTableScreen(UIState uiState, LsmEngine engine, string dataPath, Font font)
{
    private const int CardWidth = 400;
    private const int CardSpacing = CardWidth + 60;
    private const int StartX = 40;
    private const int StartY = 40;
    private const int FontSize = 16;
    private const int RowHeight = 22;
    private const int SectionPadding = 10;
    private const int BitCellSize = 10;
    
    private Camera2D _ssTableCamera = new()
    {
        Offset = new Vector2(0, ActionBar.Bottom), // room for the bars
        Zoom = 1.0f
    };

    // Set after Compact and cleared by Cleanup. Its inputs stay on screen in between.
    private CompactionVisualizerData? _compactionVisualizerData;

    private IEnumerable<IGrouping<int, SsTable>> ShownTiers =>
        engine.Tables
            .Concat(_compactionVisualizerData?.CompactedTables ?? [])
            .GroupBy(t => t.Tier)
            .OrderBy(g => g.Key);

    public void Draw()
    {
        var wheel = GetMouseWheelMove();
        if (wheel != 0)
        {
            HandleCameraZoom(ref _ssTableCamera, wheel);
        }
        
        if (IsMouseButtonDown(MouseButton.Left))
        {
            HandleCameraPan(ref _ssTableCamera);
        }
        
        BeginMode2D(_ssTableCamera);
            Rlgl.PushMatrix();
                Rlgl.Translatef(-500, 4500, 0);
                Rlgl.Rotatef(90, 0, 0, 1);
                Rlgl.Rotatef(90, 1, 0, 0);
                DrawGridCustom(200, 50, Color.DarkGray);
            Rlgl.PopMatrix();
            
            var runningY = StartY;
            
            foreach (var tier in ShownTiers)
            {
                runningY += DrawSsTableTier(StartX, runningY, tier.ToList(), tier.Key);
            }

        EndMode2D();
        
        ActionBar.Draw(0, uiState.ScreenWidth, CompactText(), font);

        if (_compactionVisualizerData is null)
        {
            DrawCompactButton();
        }
        else
        {
            DrawFileCleanupButton();
        }

        DrawDataPath();
    }

    private int DrawSsTableTier(int x, int y, List<SsTable> ssTables, int tier)
    {
        List<int> ssTableHeights = [];
        
        DrawTextEx(font, $"Tier {tier} (newest to oldest)", new Vector2(x, y), 28, 2, Color.White);
        
        var allSsTableWidth = ssTables.Count * CardSpacing;
        DrawLine(x, y + 34, x + allSsTableWidth, y + 34, Color.White);
        
        for (var i = 0; i < ssTables.Count; i++)
        {
            int ssTableX = x + i * CardSpacing;
            
            var ssTable = ssTables[i];
            ssTableHeights.Add(DrawSsTable(ssTable, i + 1, ssTableX, y + 44));
        }
        
        return ssTableHeights.DefaultIfEmpty(0).Max() + 72;
    }
    
    private int DrawSsTable(SsTable ssTable, int number, int x, int y)
    {
        var startingY = y;
        
        var dataBlock = ssTable.KvpList.ToList();
        var sparseIndex = ssTable.Index;
        var bloom = ssTable.BloomFilter;
        var meta = ssTable.Footer;
        
        var searchResult = uiState.LastSearch?.Probes.SingleOrDefault(s => s.FileName == ssTable.FileName);
        
        List<(int arrowY, int key)> arrowSources = [];

        // Header
        y += DrawHeader() + 8;

        // Bloom Filter
        y += DrawBloomFilter() + 8;

        // Sparse Index
        y += DrawSparseIndex() + 8;

        // Data Block
        var dataBlockStartY = DrawDataBlock(out int datablockHeight);
        y += datablockHeight;

        // Sparse Index arrows
        DrawSparseIndexConnections(dataBlockStartY);

        return y - startingY;

        int DrawHeader()
        {
            const int headerHeight = RowHeight + SectionPadding;

            var color = new Color(30, 41, 59, 255);

            if (_compactionVisualizerData is not null && _compactionVisualizerData.CompactedTables.Contains(ssTable))
            {
                color = _compactionVisualizerData.SsTableColor(ssTable);
            }
            
            DrawRectangleRounded(new Rectangle(x, y, CardWidth, headerHeight), 0.3f, 8, color);
            DrawTextEx(font, $"#{number}  Records: {meta.TotalRecordCount}  Sparse Index: {meta.BlockCount}",
                new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 2, Color.White);

            return headerHeight;
        }

        int DrawBloomFilter()
        {
            var bitCols = Math.Min(bloom.Size, (CardWidth - SectionPadding * 2) / (BitCellSize + 2));
            var bloomRows = (int)Math.Ceiling((double)bloom.Size / bitCols);
            var bloomHeight = bloomRows * (BitCellSize + 2) + RowHeight + SectionPadding * 2;


            bool? foundInBloomFilter = searchResult?.FoundInBloomFilter;
            
            Color bloomColor = foundInBloomFilter switch
            {
                true => Color.Green,
                false => Color.Red,
                null => Color.DarkGray
            };
            
            DrawCardSegment(x, y, CardWidth, bloomHeight, new Color(15, 23, 42, 255), bloomColor);
            DrawTextEx(font, $"Bloom Filter - Bits:{bloom.Size} - Found({searchResult?.FoundInBloomFilter.ToString() ?? "N/A"})", new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 2,
                Color.Gray);

            int gridWidth = bitCols * (BitCellSize + 2) - 2;
            int bitStartX = x + (CardWidth - gridWidth) / 2;
            int bitStartY = y + SectionPadding + RowHeight;

            for (int b = 0; b < bloom.Size; b++)
            {
                int col = b % bitCols;
                int row = b / bitCols;
                int bx = bitStartX + col * (BitCellSize + 2);
                int by = bitStartY + row * (BitCellSize + 2);
                DrawRectangle(bx, by, BitCellSize, BitCellSize,
                    bloom.Bits[b] ? new Color(99, 102, 241, 255) : new Color(30, 41, 59, 255));
                DrawRectangleLines(bx, by, BitCellSize, BitCellSize, Color.DarkGray);
            }

            return bloomHeight;
        }

        int DrawSparseIndex()
        {
            var sparseHeight = sparseIndex.KeyOffsetPairs.Count * RowHeight + RowHeight + SectionPadding * 2;

            Color sparseIndexBorderColor = searchResult?.FoundInSparseIndex switch
            {
                true => Color.Green,
                _ => Color.DarkGray
            };
            
            DrawCardSegment(x, y, CardWidth, sparseHeight, new Color(15, 23, 42, 255), sparseIndexBorderColor);
            DrawTextEx(font, "Sparse Index", new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 2,
                Color.Gray);

            int sparseRowStartY = y + SectionPadding + RowHeight;

            for (int s = 0; s < sparseIndex.KeyOffsetPairs.Count; s++)
            {
                bool? usedSparseIndexEntry = searchResult?.SparseIndexKey == sparseIndex.KeyOffsetPairs[s].Key;
                
                Color sparseIndexColor = usedSparseIndexEntry switch
                {
                    true => Color.Green,
                    _ => new Color(50, 60, 80, 255)
                };
                
                var entry = sparseIndex.KeyOffsetPairs[s];
                int ry = sparseRowStartY + s * (RowHeight + 1);
                DrawRectangleLines(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                    sparseIndexColor);
                DrawTextEx(font, $"Key: {entry.Key}  ->  offset: {entry.Offset}",
                    new Vector2(x + SectionPadding + 4, ry + 3), FontSize, 2, Color.White);
                arrowSources.Add((ry + RowHeight / 2, entry.Key));
            }

            return sparseHeight;
        }

        int DrawDataBlock(out int dataHeight)
        {
            dataHeight = dataBlock.Count * (RowHeight + 1) + RowHeight + SectionPadding * 2;
            
            DrawCardSegment(x, y, CardWidth, dataHeight, new Color(15, 23, 42, 255), Color.DarkGray);
            DrawTextEx(font, "Data Block", new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 2,
                Color.Gray);

            int dataRowStartY = y + SectionPadding + RowHeight;

            for (int d = 0; d < dataBlock.Count; d++)
            {
                var kvp = dataBlock[d];
                int ry = dataRowStartY + d * (RowHeight + 1);

                if (kvp.IsTombStoned)
                    DrawRectangle(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                        new Color(220, 38, 38, 60));

                if (_compactionVisualizerData is not null && _compactionVisualizerData.CompactionResultFileName == ssTable.FileName)
                {
                    DrawRectangle(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                        _compactionVisualizerData.KeyColor(kvp.Key));
                }
                
                Color keyColor = searchResult?.KeyValuePair?.Key == kvp.Key ? Color.Green : new Color(50, 60, 80, 255);
                
                DrawRectangleLines(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                    keyColor);
                DrawTextEx(font, $"{kvp.Key}", new Vector2(x + SectionPadding + 4, ry + 3), FontSize, 2, Color.White);
                
                DrawTextEx(font, kvp.Value, new Vector2(x + SectionPadding + 80, ry + 3), FontSize, 2, Color.White);
            }

            return dataRowStartY;
        }

        void DrawSparseIndexConnections(int dataStartY)
        {
            for (var i = 0; i < arrowSources.Count; i++)
            {
                var (arrowY, key) = arrowSources[i];
                int dataRowIndex = dataBlock.FindIndex(k => k.Key == key);

                int targetY = dataStartY + dataRowIndex * (RowHeight + 1) + RowHeight / 2;
                int arrowX = x + CardWidth - SectionPadding;

                var sparseIndexUsed = searchResult?.SparseIndexKey == key;
                
                var lineColor = sparseIndexUsed ? Color.Green : Color.White;

                DrawLineEx(
                    new Vector2(arrowX, arrowY),
                    new Vector2(arrowX + (i + 1) * 16, arrowY),
                    1.5f,
                    lineColor
                );

                DrawLineEx(
                    new Vector2(arrowX + (i + 1) * 16, arrowY),
                    new Vector2(arrowX + ((i + 1) * 16), targetY),
                    1.5f,
                    lineColor
                );

                DrawLineEx(
                    new Vector2(arrowX + ((i + 1) * 16), targetY),
                    new Vector2(arrowX, targetY),
                    1.5f,
                    lineColor
                );

                if (sparseIndexUsed)
                {
                    var lineX = x + SectionPadding / 2f;
                    var lineYStart = targetY - (RowHeight + 1) / 2f;
                    var lineYEnd = targetY + (MetaData.EntriesPerBlock - 0.5f) * (RowHeight + 1);

                    if (dataBlock.Count - MetaData.EntriesPerBlock < dataRowIndex)
                    {
                        var numRowsToInclude = dataBlock.Count - dataRowIndex - 0.5f;
                        lineYEnd = targetY + numRowsToInclude * (RowHeight + 1);
                    }
                    
                    DrawLineEx(startPos: new Vector2(lineX, lineYStart), endPos: new Vector2(lineX, lineYEnd), SectionPadding, Color.Green);
                }
            }
        }
    }

    private string CompactText()
    {
        if (_compactionVisualizerData is { } merge)
        {
            var result = merge.CompactionResultFileName is null
                ? "Every key was deleted, so there is no new table."
                : $"Merged {merge.CompactedTables.Count} tables into tier {merge.CompactedTables[0].Tier + 1}.";

            return $"{result} Cleanup clears the old ones from view.";
        }

        if (engine.PendingCompaction is { } plan)
        {
            return $"Tier {plan.Inputs[0].Tier} is full. Compact merges its {plan.Inputs.Count} tables into tier {plan.OutputTier}.";
        }

        var count = engine.Tables.Count(t => t.Tier == 1);
        return $"Tier 1 has {count} of {TieredStrategy.TablesPerMerge} tables. Compact opens at {TieredStrategy.TablesPerMerge}.";
    }

    private void DrawCompactButton()
    {
        var mouseCursor = Button.DrawActionButton(
            uiState.ScreenWidth - 100 - 10,
            "Compact",
            0,
            engine.PendingCompaction is not null,
            font,
            () =>
            {
                var result = engine.Compact(engine.PendingCompaction!);
                _compactionVisualizerData = new CompactionVisualizerData(result);
                uiState.LastSearch = null;
            }
        );
        
        uiState.SetCursor(mouseCursor);
    }

    private void DrawFileCleanupButton()
    {
        var mouseCursor = Button.DrawActionButton(
            uiState.ScreenWidth - 100 - 10,
            "Cleanup",
            0,
            true,
            font,
            () =>
            {
                _compactionVisualizerData = null;
            }
        );
        
        uiState.SetCursor(mouseCursor);
    }
    
    private void DrawDataPath()
    {
        DrawTextEx(font, dataPath, new Vector2(10, uiState.ScreenHeight - FontSize - 10), FontSize, 2, Color.White);
    }
}