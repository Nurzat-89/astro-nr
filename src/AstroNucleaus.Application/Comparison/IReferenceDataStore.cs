using AstroNucleaus.Domain.Comparison;

namespace AstroNucleaus.Application.Comparison;

/// <summary>
/// Keeps abundance data from other studies that the user imported, across sessions.
/// </summary>
public interface IReferenceDataStore
{
    Task<IReadOnlyList<ReferenceDataset>> LoadAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads a CSV/text file ("Z, A, value" or "Ge-70 value" lines) and stores it.</summary>
    Task<ReferenceDataset> ImportAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Stores changes such as a new name or quantity.</summary>
    Task UpdateAsync(ReferenceDataset dataset, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid id, CancellationToken cancellationToken = default);
}
