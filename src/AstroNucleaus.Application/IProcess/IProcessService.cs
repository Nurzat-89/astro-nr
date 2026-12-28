using AstroNucleaus.Application.RProcess;
using AstroNucleaus.Application.SProcess;
using AstroNucleaus.Domain.IProcess;

namespace AstroNucleaus.Application.IProcess;

/// <summary>
/// Runs i-process calculations with the nuclear data of the r-process (one REACLIB file for both).
/// </summary>
public sealed class IProcessService
{
    private readonly RProcessService _nuclearData;

    public IProcessService(RProcessService nuclearData)
    {
        _nuclearData = nuclearData;
    }

    public RProcessDataStatus GetStatus() => _nuclearData.GetStatus();

    public Task DownloadReaclibAsync(IProgress<SProcessProgress>? progress = null, CancellationToken cancellationToken = default) =>
        _nuclearData.DownloadReaclibAsync(progress, cancellationToken);

    public Task ImportReaclibAsync(string path, CancellationToken cancellationToken = default) =>
        _nuclearData.ImportReaclibAsync(path, cancellationToken);

    public async Task<IProcessResult> RunAsync(
        IProcessParameters parameters,
        IProgress<SProcessProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var errors = parameters.Validate();
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors), nameof(parameters));

        var data = await _nuclearData.GetDataAsync(progress, cancellationToken).ConfigureAwait(false);

        progress?.Report(new SProcessProgress("Running the network", 0));
        var networkProgress = progress is null
            ? null
            : new InlineProgress(f => progress.Report(new SProcessProgress(
                f < 0.9 ? "Neutron irradiation" : "Decay after the irradiation", f)));

        return await Task.Run(() => new IProcessCalculator(data).Run(parameters, networkProgress, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
    }

    private sealed class InlineProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
