using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AstroNucleaus.Application.Comparison;
using AstroNucleaus.Domain.Comparison;
using AstroNucleaus.Infrastructure.Endf;
using Microsoft.Extensions.Options;

namespace AstroNucleaus.Infrastructure.Comparison;

/// <summary>
/// Stores imported reference datasets as JSON in {cache}/references/references.json.
/// </summary>
public sealed class JsonReferenceDataStore : IReferenceDataStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public JsonReferenceDataStore(IOptions<EndfOptions> options)
    {
        _file = Path.Combine(options.Value.CacheDirectory, "references", "references.json");
    }

    public async Task<IReadOnlyList<ReferenceDataset>> LoadAllAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<ReferenceDataset> ImportAsync(string path, CancellationToken cancellationToken = default)
    {
        ReferenceDataset dataset;
        using (var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            dataset = ReferenceDataParser.Parse(reader, Path.GetFileNameWithoutExtension(path), Path.GetFileName(path));

        await ChangeAsync(list => list.Add(dataset), cancellationToken).ConfigureAwait(false);
        return dataset;
    }

    public Task UpdateAsync(ReferenceDataset dataset, CancellationToken cancellationToken = default) =>
        ChangeAsync(list =>
        {
            var index = list.FindIndex(d => d.Id == dataset.Id);
            if (index >= 0)
                list[index] = dataset;
        }, cancellationToken);

    public Task RemoveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(list => list.RemoveAll(d => d.Id == id), cancellationToken);

    private async Task ChangeAsync(Action<List<ReferenceDataset>> change, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var list = (await ReadAsync(cancellationToken).ConfigureAwait(false)).ToList();
            change(list);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var temporary = _file + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(list, Json), cancellationToken).ConfigureAwait(false);
            File.Move(temporary, _file, overwrite: true);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IReadOnlyList<ReferenceDataset>> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_file))
            return [];
        var text = await File.ReadAllTextAsync(_file, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<List<ReferenceDataset>>(text, Json) ?? [];
    }
}
