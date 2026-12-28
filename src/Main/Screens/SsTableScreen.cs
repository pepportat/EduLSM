using System.Numerics;
using Core.Compaction;
using Core.Engine;
using Core.SSTables.IoHelpers;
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
    private const int CardWidth = 340;
    private const int CardGap = 40;
    private const int CardSpacing = CardWidth + CardGap;
    private const int StartX = 20;
    private const int StartY = 20;
    private const int FooterHeight = 32;
    private const int FontSize = 16;
    private const int RowHeight = 22;
    private const int SectionPadding = 10;
    private const int BitCellSize = 10;
    private const double CleanupDelay = 0.5; // seconds
    
    private static readonly Camera2D StartCamera = new()
    {
        Offset = new Vector2(0, ActionBar.Bottom), // room for the bars
        Zoom = 1.0f
    };

    private Camera2D _ssTableCamera = StartCamera;

    // Set after Compact and cleared by Cleanup. Its inputs stay on screen in between.
    private CompactionVisualizerData? _compactionVisualizerData;
    private double _compactedAt;

    private IEnumerable<IGrouping<int, SsTable>> ShownTiers =>
        engine.Tables
            .Concat(_compactionVisualizerData?.CompactedTables ?? [])
            .GroupBy(t => t.Tier)
            .OrderBy(g => g.Key);

    public void Draw()
    {
        HandleCamera(ref _ssTableCamera, StartCamera,
            new Rectangle(0, ActionBar.Bottom, uiState.ScreenWidth, uiState.ScreenHeight - ActionBar.Bottom - FooterHeight));

        BeginMode2D(_ssTableCamera);
            Rlgl.PushMatrix();
                Rlgl.Translatef(-500, 4500, 0);
                Rlgl.Rotatef(90, 0, 0, 1);
                Rlgl.Rotatef(90, 1, 0, 0);
                DrawGridCustom(200, 50, Palette.Grid);
            Rlgl.PopMatrix();
            
            var runningY = StartY;
            
            foreach (var tier in ShownTiers)
            {
                runningY += DrawSsTableTier(StartX, runningY, tier.ToList(), tier.Key);
            }

        EndMode2D();
        
        ActionBar.Draw(0, uiState.ScreenWidth, CompactText(), Palette.Text, font);
        DrawSearchTitle();

        if (_compactionVisualizerData is null)
        {
            DrawCompactButton();
        }
        else
        {
            DrawFileCleanupButton();
        }

        if (!ShownTiers.Any())
        {
            DrawTextEx(font, "There are no SSTables yet. Fill the memtable and flush it to write the first one.",
                new Vector2(StartX, ActionBar.Bottom + StartY), 18, 1, Palette.QuietText);
        }

        DrawFooter();
    }

    private int DrawSsTableTier(int x, int y, List<SsTable> ssTables, int tier)
    {
        List<int> ssTableHeights = [];
        
        DrawTextEx(font, $"Tier {tier}", new Vector2(x, y), 24, 1, Palette.Text);
        DrawTextEx(font, ssTables.Count == 1 ? "1 table" : $"{ssTables.Count} tables, newest first", new Vector2(x + 80, y + 6), FontSize, 1, Palette.QuietText);
        
        var allSsTableWidth = ssTables.Count * CardSpacing - CardGap;
        DrawLine(x, y + 34, x + allSsTableWidth, y + 34, Palette.Line);
        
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
        
        var search = uiState.LastSearch;
        var searchResult = search?.Probes.SingleOrDefault(s => s.FileName == ssTable.FileName);

        // The color of the answer on the table that has it. Other tables stay quiet.
        var answerColor = searchResult is not null && searchResult == search!.FoundIn
            ? SearchResultView.ColorOf(search, Palette.Text)
            : Palette.QuietText;
        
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

            var color = Palette.Node;
            var textColor = Palette.Text;

            if (_compactionVisualizerData is not null && _compactionVisualizerData.CompactedTables.Contains(ssTable))
            {
                color = _compactionVisualizerData.SsTableColor(ssTable);
                textColor = Palette.DarkText;
            }
            
            DrawRectangleRounded(new Rectangle(x, y, CardWidth, headerHeight), 0.3f, 8, color);
            DrawTextEx(font, $"#{number}, {meta.TotalRecordCount} keys", new Vector2(x + SectionPadding, y + 8), FontSize, 1, textColor);

            if (searchResult is not null)
            {
                var status = SearchResultView.TableText(search!, searchResult);
                var width = MeasureTextEx(font, status, FontSize, 1).X;
                DrawTextEx(font, status, new Vector2(x + CardWidth - SectionPadding - width, y + 8), FontSize, 1, answerColor);
            }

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
                true => Palette.CheckedBit,
                false => Palette.Warning,
                null => Palette.Line
            };
            
            DrawCardSegment(x, y, CardWidth, bloomHeight, Palette.Card, bloomColor);

            var bloomText = foundInBloomFilter switch
            {
                true => "Bloom filter: every checked bit is on",
                false => "Bloom filter: a checked bit is off",
                null => $"Bloom filter: {bloom.Size} bits"
            };

            DrawTextEx(font, bloomText, new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 1, Palette.QuietText);

            // The bits that the search looked at
            HashSet<int> checkedBits = searchResult is not null && bloom.Size > 0
                ? BloomFilterHashing.GetPositions(search!.Key, bloom.HashCount, bloom.Size).ToHashSet()
                : [];

            int gridWidth = bitCols * (BitCellSize + 2) - 2;
            int bitStartX = x + (CardWidth - gridWidth) / 2;
            int bitStartY = y + SectionPadding + RowHeight;

            for (int b = 0; b < bloom.Size; b++)
            {
                int col = b % bitCols;
                int row = b / bitCols;
                int bx = bitStartX + col * (BitCellSize + 2);
                int by = bitStartY + row * (BitCellSize + 2);
                var isChecked = checkedBits.Contains(b);
                var onColor = isChecked ? Palette.CheckedBit : Palette.Bit;

                DrawRectangle(bx, by, BitCellSize, BitCellSize, bloom.Bits[b] ? onColor : Palette.Node);

                if (isChecked && !bloom.Bits[b])
                {
                    DrawRectangleLinesEx(new Rectangle(bx, by, BitCellSize, BitCellSize), 2, Palette.Warning);
                }
            }

            return bloomHeight;
        }

        int DrawSparseIndex()
        {
            var sparseHeight = sparseIndex.KeyOffsetPairs.Count * RowHeight + RowHeight + SectionPadding * 2;

            Color sparseIndexBorderColor = searchResult?.FoundInSparseIndex switch
            {
                true => Palette.CheckedBit,
                _ => Palette.Line
            };
            
            DrawCardSegment(x, y, CardWidth, sparseHeight, Palette.Card, sparseIndexBorderColor);
            DrawTextEx(font, "Sparse index", new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 1,
                Palette.QuietText);

            int sparseRowStartY = y + SectionPadding + RowHeight;

            for (int s = 0; s < sparseIndex.KeyOffsetPairs.Count; s++)
            {
                bool? usedSparseIndexEntry = searchResult?.SparseIndexKey == sparseIndex.KeyOffsetPairs[s].Key;
                
                Color sparseIndexColor = usedSparseIndexEntry switch
                {
                    true => Palette.CheckedBit,
                    _ => Palette.Line
                };
                
                var entry = sparseIndex.KeyOffsetPairs[s];
                int ry = sparseRowStartY + s * (RowHeight + 1);
                DrawRectangleLines(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                    sparseIndexColor);
                DrawTextEx(font, $"Key {entry.Key} at offset {entry.Offset}",
                    new Vector2(x + SectionPadding + 4, ry + 3), FontSize, 1, Palette.Text);
                arrowSources.Add((ry + RowHeight / 2, entry.Key));
            }

            return sparseHeight;
        }

        int DrawDataBlock(out int dataHeight)
        {
            dataHeight = dataBlock.Count * (RowHeight + 1) + RowHeight + SectionPadding * 2;
            
            DrawCardSegment(x, y, CardWidth, dataHeight, Palette.Card, Palette.Line);
            DrawTextEx(font, "Data block", new Vector2(x + SectionPadding, y + SectionPadding), FontSize, 1,
                Palette.QuietText);

            int dataRowStartY = y + SectionPadding + RowHeight;

            for (int d = 0; d < dataBlock.Count; d++)
            {
                var kvp = dataBlock[d];
                int ry = dataRowStartY + d * (RowHeight + 1);
                var textColor = kvp.IsTombStoned ? Palette.Deleted : Palette.Text;

                if (_compactionVisualizerData is not null && _compactionVisualizerData.CompactionResultFileName == ssTable.FileName)
                {
                    DrawRectangle(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                        _compactionVisualizerData.KeyColor(kvp.Key));
                    textColor = Palette.DarkText;
                }
                
                Color keyColor = searchResult?.KeyValuePair?.Key == kvp.Key ? answerColor : Palette.Line;
                
                DrawRectangleLines(x + SectionPadding, ry, CardWidth - SectionPadding * 2, RowHeight,
                    keyColor);
                DrawTextEx(font, $"{kvp.Key}", new Vector2(x + SectionPadding + 4, ry + 3), FontSize, 1, textColor);
                
                DrawTextEx(font, kvp.IsTombStoned ? "deleted" : kvp.Value, new Vector2(x + SectionPadding + 80, ry + 3), FontSize, 1, textColor);
            }

            return dataRowStartY;
        }

        void DrawSparseIndexConnections(int dataStartY)
        {
            // The lines share the gap between two cards, so they never reach the next one
            var lineStep = Math.Min(16f, (CardGap + SectionPadding - 6f) / Math.Max(arrowSources.Count, 1));

            for (var i = 0; i < arrowSources.Count; i++)
            {
                var (arrowY, key) = arrowSources[i];
                int dataRowIndex = dataBlock.FindIndex(k => k.Key == key);

                int targetY = dataStartY + dataRowIndex * (RowHeight + 1) + RowHeight / 2;
                int arrowX = x + CardWidth - SectionPadding;

                var sparseIndexUsed = searchResult?.SparseIndexKey == key;
                
                var lineColor = sparseIndexUsed ? Palette.CheckedBit : Palette.Border;

                DrawLineEx(
                    new Vector2(arrowX, arrowY),
                    new Vector2(arrowX + (i + 1) * lineStep, arrowY),
                    1.5f,
                    lineColor
                );

                DrawLineEx(
                    new Vector2(arrowX + (i + 1) * lineStep, arrowY),
                    new Vector2(arrowX + (i + 1) * lineStep, targetY),
                    1.5f,
                    lineColor
                );

                DrawLineEx(
                    new Vector2(arrowX + (i + 1) * lineStep, targetY),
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
                    
                    DrawLineEx(startPos: new Vector2(lineX, lineYStart), endPos: new Vector2(lineX, lineYEnd), SectionPadding / 2f, Palette.CheckedBit);
                }
            }
        }
    }

    /// <summary>
    /// Says which key the marks on the tables are about, to the left of the button
    /// </summary>
    private void DrawSearchTitle()
    {
        if (uiState.LastSearch is not { } search)
        {
            return;
        }

        const int fontSize = 18;
        const int buttonRoom = 130;

        var text = $"Search for {SearchResultView.Title(search)}";
        var width = MeasureTextEx(font, text, fontSize, 1).X;
        var position = new Vector2(uiState.ScreenWidth - buttonRoom - width, (ActionBar.Top + ActionBar.Bottom - fontSize) / 2f);

        DrawTextEx(font, text, position, fontSize, 1, SearchResultView.ColorOf(search, Palette.Warning));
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
        Button.DrawActionButton(
            uiState,
            "Compact",
            engine.PendingCompaction is not null,
            font,
            () =>
            {
                var result = engine.Compact(engine.PendingCompaction!);
                _compactionVisualizerData = new CompactionVisualizerData(result);
                _compactedAt = GetTime();
                uiState.LastSearch = null;
            }
        );
    }

    private void DrawFileCleanupButton()
    {
        // Cleanup takes the place of Compact, so the second click of a double-click must not press it
        Button.DrawActionButton(
            uiState,
            "Cleanup",
            GetTime() - _compactedAt > CleanupDelay,
            font,
            () =>
            {
                _compactionVisualizerData = null;
            }
        );
    }
    
    private void DrawFooter()
    {
        var y = uiState.ScreenHeight - FooterHeight;

        DrawRectangle(0, y, uiState.ScreenWidth, FooterHeight, Palette.Bar);
        DrawLine(0, y, uiState.ScreenWidth, y, Palette.Line);
        DrawTextEx(font, $"Data folder: {dataPath}", new Vector2(StartX, y + 8), FontSize, 1, Palette.QuietText);

        const string help = "Drag to pan. Wheel to zoom. Home resets the view.";
        var helpWidth = MeasureTextEx(font, help, FontSize, 1).X;
        DrawTextEx(font, help, new Vector2(uiState.ScreenWidth - StartX - helpWidth, y + 8), FontSize, 1, Palette.QuietText);
    }
}