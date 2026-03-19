using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using ShEditor.Models;
using ShEditor.Profiles;

namespace ShEditor.Services;

public sealed class ParsecBinarySDataService
{
    private Assembly? _parsecAssembly;
    private Type? _episodeType;
    private Type? _readerType;
    private Dictionary<string, string>? _typeLookup;

    public SDataDocument Load(string parsecDllPath, string dataPath, string? textPath)
    {
        EnsureParsecLoaded(parsecDllPath);

        var profile = SDataProfileRegistry.Resolve(dataPath);
        var dataRoot = ReadRoot(ResolveTypeFullName(Path.GetFileNameWithoutExtension(dataPath), profile.ExplicitDataTypeName), dataPath);
        var dataRecords = ExtractRecords(dataRoot).ToList();

        object? textRoot = null;
        var textByKey = new Dictionary<string, ExtractedRecord>(StringComparer.OrdinalIgnoreCase);
        List<ExtractedRecord>? textRecords = null;
        if (!string.IsNullOrWhiteSpace(textPath) && File.Exists(textPath))
        {
            var textStem = Path.GetFileNameWithoutExtension(textPath);
            textRoot = ReadRoot(ResolveTypeFullName(textStem, profile.ExplicitTextTypeName), textPath);
            textRecords = ExtractRecords(textRoot).ToList();
            for (var i = 0; i < textRecords.Count; i++)
            {
                var key = MakeKey(textRecords[i], profile, i + 1);
                textByKey[key] = textRecords[i];
            }
        }

        var records = new List<SDataRecord>(dataRecords.Count);
        for (var i = 0; i < dataRecords.Count; i++)
        {
            var dataRecord = dataRecords[i];
            var key = MakeKey(dataRecord, profile, i + 1);
            textByKey.TryGetValue(key, out var matchedTextRecord);
            if (matchedTextRecord is null && textRecords is not null && i < textRecords.Count)
                matchedTextRecord = textRecords[i];

            var entry = new SDataRecord
            {
                Profile = profile,
                SectionName = dataRecord.SectionName,
                RowIndex = i + 1,
                PrimaryKey = ReadInt(dataRecord.Record, profile.PrimaryKeyCandidates.ToArray()),
                SecondaryKey = ReadInt(dataRecord.Record, profile.SecondaryKeyCandidates.ToArray()),
                DataRecord = dataRecord.Record,
                TextRecord = matchedTextRecord?.Record
            };

            foreach (var prop in ReadSimpleProperties(dataRecord.Record))
            {
                entry.DataFieldOrder.Add(prop.Name);
                entry.DataFields[prop.Name] = prop.Value;
            }

            if (matchedTextRecord is not null)
            {
                foreach (var prop in ReadSimpleProperties(matchedTextRecord.Record))
                {
                    entry.TextFieldOrder.Add(prop.Name);
                    entry.TextFields[prop.Name] = prop.Value;
                }
            }

            entry.RebuildRows();
            records.Add(entry);
        }

        return new SDataDocument
        {
            DataPath = dataPath,
            TextPath = textRoot is null ? null : textPath,
            DataRoot = dataRoot,
            TextRoot = textRoot,
            Records = records.OrderBy(x => x.RowIndex).ToList(),
            EpisodeName = ResolveEpisodeName(),
            Profile = profile
        };
    }

    public void SaveData(string parsecDllPath, SDataDocument document, bool createBackup)
    {
        EnsureParsecLoaded(parsecDllPath);

        if (createBackup)
            BackupFile(document.DataPath);

        foreach (var record in document.Records)
        {
            if (record.DataRecord is not null)
                ApplyFields(record.DataRecord, record.DataFields);
        }

        WriteRoot(document.DataRoot, document.DataPath);
    }

    public void SaveText(string parsecDllPath, SDataDocument document, bool createBackup)
    {
        EnsureParsecLoaded(parsecDllPath);

        if (!document.HasText || document.TextRoot is null || string.IsNullOrWhiteSpace(document.TextPath))
            throw new InvalidOperationException("No text document is currently loaded.");

        if (createBackup)
            BackupFile(document.TextPath);

        foreach (var record in document.Records)
        {
            if (record.TextRecord is not null)
                ApplyFields(record.TextRecord, record.TextFields);
        }

        WriteRoot(document.TextRoot, document.TextPath);
    }

    private void EnsureParsecLoaded(string parsecDllPath)
    {
        if (_parsecAssembly is not null)
            return;

        if (!File.Exists(parsecDllPath))
            throw new FileNotFoundException("Parsec.dll not found", parsecDllPath);

        var directory = Path.GetDirectoryName(parsecDllPath)!;
        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var name = new AssemblyName(args.Name).Name;
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var dependencyPath = Path.Combine(directory, name + ".dll");
            return File.Exists(dependencyPath) ? Assembly.LoadFrom(dependencyPath) : null;
        };

        _parsecAssembly = Assembly.LoadFrom(parsecDllPath);
        _episodeType = _parsecAssembly.GetType("Parsec.Common.Episode")
            ?? throw new InvalidOperationException("Parsec.Common.Episode not found.");
        _readerType = _parsecAssembly.GetType("Parsec.ParsecReader")
            ?? throw new InvalidOperationException("Parsec.ParsecReader not found.");
        _typeLookup = _parsecAssembly.GetTypes()
            .Where(x => !string.IsNullOrWhiteSpace(x.FullName))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                x => x.Key,
                x => x.OrderByDescending(t => t.FullName!.Contains(".Shaiya.", StringComparison.OrdinalIgnoreCase))
                      .ThenBy(t => t.FullName, StringComparer.OrdinalIgnoreCase)
                      .First().FullName!,
                StringComparer.OrdinalIgnoreCase);
    }

    private string ResolveTypeFullName(string fileStem, string? explicitFullTypeName)
    {
        if (!string.IsNullOrWhiteSpace(explicitFullTypeName))
        {
            var direct = _parsecAssembly!.GetType(explicitFullTypeName, false, true);
            if (direct is not null)
                return direct.FullName!;
        }

        foreach (var candidate in EnumerateTypeStemCandidates(fileStem))
        {
            if (_typeLookup is not null && _typeLookup.TryGetValue(candidate, out var resolved))
                return resolved;
        }

        throw new InvalidOperationException($"{fileStem} could not be resolved inside Parsec.dll");
    }

    private static IEnumerable<string> EnumerateTypeStemCandidates(string fileStem)
    {
        yield return fileStem;

        var index = fileStem.LastIndexOf('_');
        if (index > 0)
            yield return fileStem[..index];

        if (fileStem.EndsWith("Text_usa", StringComparison.OrdinalIgnoreCase))
            yield return fileStem[..^4];
    }

    private object ReadRoot(string fullTypeName, string filePath)
    {
        var targetType = _parsecAssembly!.GetType(fullTypeName)
            ?? throw new InvalidOperationException($"{fullTypeName} not found in Parsec.dll");

        foreach (var methodName in new[] { "FromFile", "ReadFromFile", "LoadFromFile" })
        {
            var candidates = _readerType!.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(x => x.IsGenericMethodDefinition && x.Name == methodName)
                .ToArray();

            foreach (var method in candidates)
            {
                var parameters = method.GetParameters();
                if (parameters.Length == 0 || parameters[0].ParameterType != typeof(string))
                    continue;

                var args = new List<object?> { filePath };
                if (parameters.Length >= 2 && parameters[1].ParameterType == _episodeType)
                    args.Add(ResolveEpisodeValue());

                for (var i = args.Count; i < parameters.Length; i++)
                {
                    var parameter = parameters[i];
                    if (parameter.HasDefaultValue)
                    {
                        args.Add(parameter.DefaultValue);
                        continue;
                    }

                    if (parameter.ParameterType == typeof(Encoding))
                        args.Add(Encoding.ASCII);
                    else
                        args.Add(parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null);
                }

                try
                {
                    return method.MakeGenericMethod(targetType).Invoke(null, args.ToArray())
                        ?? throw new InvalidOperationException($"{methodName} returned null for {filePath}");
                }
                catch (TargetInvocationException ex)
                {
                    if (ex.InnerException is not null)
                        continue;
                }
            }
        }

        throw new InvalidOperationException("No compatible Parsec reader method was found.");
    }

    private IEnumerable<ExtractedRecord> ExtractRecords(object root)
    {
        var extracted = new List<ExtractedRecord>();
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        CollectRecords(root, string.Empty, 0, extracted, visited);

        if (extracted.Count > 0)
            return extracted;

        throw new InvalidOperationException($"Could not find record collection on {root.GetType().FullName}");
    }

    private void CollectRecords(object current, string path, int depth, List<ExtractedRecord> extracted, HashSet<object> visited)
    {
        if (depth > 3 || !visited.Add(current))
            return;

        var props = current.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.CanRead)
            .OrderBy(x => x.MetadataToken)
            .ToArray();

        foreach (var prop in props)
        {
            if (prop.PropertyType == typeof(string))
                continue;

            object? value;
            try
            {
                value = prop.GetValue(current);
            }
            catch
            {
                continue;
            }

            if (value is null)
                continue;

            var sectionPath = string.IsNullOrWhiteSpace(path) ? prop.Name : path + "." + prop.Name;

            if (value is IEnumerable enumerable && prop.PropertyType != typeof(string))
            {
                var list = enumerable.Cast<object?>().Where(x => x is not null).Cast<object>().ToList();
                if (list.Count == 0)
                    continue;

                if (LooksLikeRecordType(list[0].GetType()))
                {
                    var cleanedSection = CleanSectionPath(sectionPath);
                    foreach (var item in list)
                        extracted.Add(new ExtractedRecord(cleanedSection, item));
                    continue;
                }

                if (depth < 2)
                {
                    foreach (var item in list.Take(8))
                        CollectRecords(item, sectionPath, depth + 1, extracted, visited);
                }

                continue;
            }

            if (depth < 2 && LooksLikeContainerType(prop.PropertyType))
                CollectRecords(value, sectionPath, depth + 1, extracted, visited);
        }
    }

    private static string CleanSectionPath(string sectionPath)
    {
        if (string.IsNullOrWhiteSpace(sectionPath))
            return string.Empty;

        var parts = sectionPath
            .Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !part.Equals("Fields", StringComparison.OrdinalIgnoreCase)
                        && !part.Equals("Items", StringComparison.OrdinalIgnoreCase)
                        && !part.Equals("Entries", StringComparison.OrdinalIgnoreCase)
                        && !part.Equals("Records", StringComparison.OrdinalIgnoreCase)
                        && !part.Equals("Values", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return parts.Length == 0 ? sectionPath : string.Join(".", parts);
    }

    private static bool LooksLikeContainerType(Type type)
    {
        if (type == typeof(string))
            return false;
        if (IsSimpleType(type))
            return false;
        if (typeof(IEnumerable).IsAssignableFrom(type))
            return false;
        return type.IsClass || (type.IsValueType && !type.IsPrimitive && !type.IsEnum);
    }

    private string MakeKey(ExtractedRecord record, SDataProfile profile, int rowIndex)
    {
        var primary = ReadInt(record.Record, profile.PrimaryKeyCandidates.ToArray());
        var secondary = ReadInt(record.Record, profile.SecondaryKeyCandidates.ToArray());
        var baseKey = primary == 0 && secondary == 0
            ? $"row:{rowIndex}"
            : $"{primary}:{secondary}";

        return string.IsNullOrWhiteSpace(record.SectionName)
            ? baseKey
            : $"{record.SectionName}:{baseKey}";
    }

    private static bool LooksLikeRecordType(Type type)
    {
        if (type == typeof(string))
            return false;

        if (type.Name.EndsWith("Record", StringComparison.OrdinalIgnoreCase))
            return true;

        var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(x => x.CanRead).ToArray();
        if (props.Length == 0)
            return false;

        return props.Any(x => IsSimpleType(x.PropertyType));
    }

    private int ReadInt(object obj, params string[] names)
    {
        foreach (var name in names)
        {
            var prop = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (prop is null)
                continue;

            var value = prop.GetValue(obj);
            try
            {
                return value is null ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return 0;
            }
        }

        return 0;
    }

    private IReadOnlyList<SimplePropertyValue> ReadSimpleProperties(object record)
    {
        var result = new List<SimplePropertyValue>();
        var props = record.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.CanRead)
            .OrderBy(x => x.MetadataToken);

        foreach (var prop in props)
        {
            if (!IsSimpleType(prop.PropertyType))
                continue;
            result.Add(new SimplePropertyValue(prop.Name, ConvertToString(prop.GetValue(record))));
        }

        return result;
    }

    private void ApplyFields(object record, IReadOnlyDictionary<string, string> fields)
    {
        var props = record.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.CanRead && x.CanWrite);

        foreach (var prop in props)
        {
            if (!fields.TryGetValue(prop.Name, out var rawValue))
                continue;
            if (!TryConvertFromString(rawValue, prop.PropertyType, out var converted))
                continue;
            prop.SetValue(record, converted);
        }
    }

    private void WriteRoot(object root, string filePath)
    {
        var rootType = root.GetType();

        foreach (var methodName in new[] { "WriteToFile", "SaveToFile", "ToFile" })
        {
            var candidates = _readerType!.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(x => x.IsGenericMethodDefinition && x.Name == methodName)
                .ToArray();

            foreach (var method in candidates)
            {
                var parameters = method.GetParameters();
                if (parameters.Length < 2)
                    continue;
                if (parameters[0].ParameterType != rootType && parameters[1].ParameterType != rootType)
                    continue;

                var args = BuildWriterArguments(parameters, root, filePath);
                if (args is null)
                    continue;

                try
                {
                    method.MakeGenericMethod(rootType).Invoke(null, args);
                    return;
                }
                catch (TargetInvocationException ex)
                {
                    if (ex.InnerException is not null)
                        continue;
                }
            }
        }

        throw new InvalidOperationException("No compatible Parsec writer method was found.");
    }

    private object?[]? BuildWriterArguments(ParameterInfo[] parameters, object root, string filePath)
    {
        var args = new object?[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            var parameter = parameters[i];
            if (parameter.ParameterType == root.GetType())
            {
                args[i] = root;
                continue;
            }
            if (parameter.ParameterType == typeof(string))
            {
                args[i] = filePath;
                continue;
            }
            if (_episodeType is not null && parameter.ParameterType == _episodeType)
            {
                args[i] = ResolveEpisodeValue();
                continue;
            }
            if (parameter.ParameterType == typeof(Encoding))
            {
                args[i] = Encoding.ASCII;
                continue;
            }
            if (parameter.HasDefaultValue)
            {
                args[i] = parameter.DefaultValue;
                continue;
            }

            args[i] = parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null;
        }

        return args;
    }

    private object ResolveEpisodeValue()
    {
        var names = Enum.GetNames(_episodeType!);
        var preferred = names.FirstOrDefault(x => x.Equals("Episode8", StringComparison.OrdinalIgnoreCase))
            ?? names.FirstOrDefault(x => x.Equals("EP8", StringComparison.OrdinalIgnoreCase))
            ?? names.LastOrDefault()
            ?? throw new InvalidOperationException("No episode enum values were found in Parsec.");

        return Enum.Parse(_episodeType!, preferred, ignoreCase: true);
    }

    private string ResolveEpisodeName()
        => Enum.GetName(_episodeType!, ResolveEpisodeValue()) ?? "Unknown";

    private static bool IsSimpleType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsEnum
            || type == typeof(string)
            || type == typeof(bool)
            || type == typeof(byte)
            || type == typeof(sbyte)
            || type == typeof(short)
            || type == typeof(ushort)
            || type == typeof(int)
            || type == typeof(uint)
            || type == typeof(long)
            || type == typeof(ulong)
            || type == typeof(float)
            || type == typeof(double)
            || type == typeof(decimal)
            || type == typeof(char)
            || type == typeof(DateTime);
    }

    private static string ConvertToString(object? value)
    {
        if (value is null)
            return string.Empty;

        return value switch
        {
            bool b => b ? "true" : "false",
            DateTime dt => dt.ToString("O", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };
    }

    private static bool TryConvertFromString(string rawValue, Type targetType, out object? result)
    {
        var actualType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        try
        {
            if (actualType == typeof(string))
            {
                result = rawValue;
                return true;
            }
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                result = Nullable.GetUnderlyingType(targetType) is not null ? null : Activator.CreateInstance(actualType);
                return true;
            }
            if (actualType.IsEnum)
            {
                result = Enum.Parse(actualType, rawValue, ignoreCase: true);
                return true;
            }
            if (actualType == typeof(bool))
            {
                if (bool.TryParse(rawValue, out var b))
                {
                    result = b;
                    return true;
                }
                if (rawValue == "0" || rawValue == "1")
                {
                    result = rawValue == "1";
                    return true;
                }
            }

            if (actualType == typeof(byte)) { result = byte.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(sbyte)) { result = sbyte.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(short)) { result = short.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(ushort)) { result = ushort.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(int)) { result = int.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(uint)) { result = uint.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(long)) { result = long.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(ulong)) { result = ulong.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(float)) { result = float.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(double)) { result = double.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(decimal)) { result = decimal.Parse(rawValue, CultureInfo.InvariantCulture); return true; }
            if (actualType == typeof(char)) { result = rawValue[0]; return true; }
            if (actualType == typeof(DateTime)) { result = DateTime.Parse(rawValue, CultureInfo.InvariantCulture); return true; }

            result = Convert.ChangeType(rawValue, actualType, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            result = null;
            return false;
        }
    }

    private sealed record ExtractedRecord(string SectionName, object Record);

private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
{
    public static readonly ReferenceEqualityComparer Instance = new();
    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);
    public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
}
    private sealed record SimplePropertyValue(string Name, string Value);

    private static void BackupFile(string filePath)
    {
        if (!File.Exists(filePath))
            return;

        var backup = filePath + ".bak_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        File.Copy(filePath, backup, overwrite: true);
    }
}
