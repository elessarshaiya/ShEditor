using System.IO;
using Microsoft.VisualBasic.FileIO;
using ShEditor.Models;

namespace ShEditor.Services;

public sealed class SeparatedCsvService
{
    public void ExportData(string path, IReadOnlyCollection<SDataRecord> records)
        => WriteCsv(
            path,
            records,
            records.SelectMany(x => x.DataFieldOrder)
                .Concat(records.SelectMany(x => x.DataFields.Keys))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            x => x.DataFields);

    public void ExportText(string path, IReadOnlyCollection<SDataRecord> records)
        => WriteCsv(
            path,
            records,
            records.SelectMany(x => x.TextFieldOrder)
                .Concat(records.SelectMany(x => x.TextFields.Keys))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            x => x.TextFields);

    public int ImportData(string path, IReadOnlyCollection<SDataRecord> records)
        => ImportCsv(path, records, x => x.DataFields, x => x.DataFieldOrder);

    public int ImportText(string path, IReadOnlyCollection<SDataRecord> records)
        => ImportCsv(path, records, x => x.TextFields, x => x.TextFieldOrder);

    private static void WriteCsv(
        string path,
        IReadOnlyCollection<SDataRecord> records,
        IReadOnlyList<string> fieldNames,
        Func<SDataRecord, Dictionary<string, string>> selector)
    {
        using var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(false));
        var sample = records.FirstOrDefault();
        var keyA = sample?.Profile.PrimaryKeyLabel ?? "KeyA";
        var keyB = sample?.Profile.SecondaryKeyLabel ?? "KeyB";

        var header = new List<string> { "RecordKey", "RowIndex", keyA, keyB };
        header.AddRange(fieldNames);
        writer.WriteLine(string.Join(",", header.Select(EscapeCsv)));

        foreach (var record in records.OrderBy(x => x.RowIndex))
        {
            var source = selector(record);
            var row = new List<string>
            {
                record.Key,
                record.RowIndex.ToString(),
                record.PrimaryKey.ToString(),
                record.SecondaryKey.ToString()
            };

            foreach (var field in fieldNames)
                row.Add(source.TryGetValue(field, out var value) ? value : string.Empty);

            writer.WriteLine(string.Join(",", row.Select(EscapeCsv)));
        }
    }

    private static int ImportCsv(
        string path,
        IReadOnlyCollection<SDataRecord> records,
        Func<SDataRecord, Dictionary<string, string>> selector,
        Func<SDataRecord, List<string>> orderSelector)
    {
        var byKey = records.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);
        var byRow = records.ToDictionary(x => x.RowIndex);
        var updated = 0;

        using var parser = new TextFieldParser(path, System.Text.Encoding.UTF8)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(",");

        var header = parser.ReadFields() ?? throw new InvalidOperationException("CSV header could not be read.");
        var headerIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Length; i++)
            headerIndex[header[i]] = i;

        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields() ?? Array.Empty<string>();
            var record = ResolveTargetRecord(fields, headerIndex, byKey, byRow);
            if (record is null)
                continue;

            var target = selector(record);
            var targetOrder = orderSelector(record);
            foreach (var column in header)
            {
                if (column.Equals("RecordKey", StringComparison.OrdinalIgnoreCase)
                    || column.Equals("RowIndex", StringComparison.OrdinalIgnoreCase)
                    || column.Equals(record.Profile.PrimaryKeyLabel, StringComparison.OrdinalIgnoreCase)
                    || column.Equals(record.Profile.SecondaryKeyLabel, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                target[column] = ReadField(fields, headerIndex, column);
                if (!targetOrder.Contains(column, StringComparer.OrdinalIgnoreCase))
                    targetOrder.Add(column);
            }

            record.RebuildRows();
            updated++;
        }

        return updated;
    }

    private static SDataRecord? ResolveTargetRecord(
        string[] fields,
        Dictionary<string, int> headerIndex,
        Dictionary<string, SDataRecord> byKey,
        Dictionary<int, SDataRecord> byRow)
    {
        var recordKey = ReadField(fields, headerIndex, "RecordKey");
        if (!string.IsNullOrWhiteSpace(recordKey) && byKey.TryGetValue(recordKey, out var byExactKey))
            return byExactKey;

        var rowIndexRaw = ReadField(fields, headerIndex, "RowIndex");
        if (int.TryParse(rowIndexRaw, out var rowIndex) && byRow.TryGetValue(rowIndex, out var byRowRecord))
            return byRowRecord;

        return null;
    }

    private static string ReadField(string[] fields, Dictionary<string, int> headerIndex, string column)
        => headerIndex.TryGetValue(column, out var idx) && idx < fields.Length ? fields[idx] : string.Empty;

    private static string EscapeCsv(string? value)
    {
        value ??= string.Empty;

        if (value.Contains('"'))
            value = value.Replace("\"", "\"\"");

        if (value.Contains(',') || value.Contains('"') || value.Contains('\r') || value.Contains('\n'))
            return $"\"{value}\"";

        return value;
    }
}
