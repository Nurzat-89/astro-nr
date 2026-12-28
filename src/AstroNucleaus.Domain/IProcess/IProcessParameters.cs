using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.IProcess;

/// <summary>
/// One-zone i-process conditions: constant temperature and neutron density until a given neutron exposure is
/// reached, then the neutron source switches off and the products decay.
/// </summary>
public sealed record IProcessParameters
{
    private const double Boltzmann = 1.380649e-16;     // erg/K
    private const double NeutronMass = 1.67492750e-24; // g
    private const double PerCm2InInverseMillibarn = 1e27;

    /// <summary>Temperature in GK (about 0.15–0.3 in He-burning zones that ingest protons).</summary>
    public required double TemperatureGK { get; init; }

    /// <summary>Neutron number density in cm⁻³ (typically 10¹³–10¹⁵, between the s- and the r-process).</summary>
    public required double NeutronDensity { get; init; }

    /// <summary>Time-integrated neutron flux τ = n_n·v_T·t in mb⁻¹.</summary>
    public required double Exposure { get; init; }

    /// <summary>Heavy nuclei at the start: ⁵⁶Fe alone, or the solar isotopic mix from Fe up to <see cref="MaxZ"/>.</summary>
    public InitialComposition Composition { get; init; } = InitialComposition.Solar;

    /// <summary>Heaviest element in the network; β decays beyond it are counted as lost.</summary>
    public int MaxZ { get; init; } = 83;

    /// <summary>Time steps of the irradiation.</summary>
    public int TimeSteps { get; init; } = 2000;

    /// <summary>How long the products decay after the irradiation, in years (10¹⁰ yr: an old metal-poor star).</summary>
    public double DecayYears { get; init; } = 1e10;

    /// <summary>Most probable thermal neutron velocity v_T = √(2kT/m_n) in cm/s.</summary>
    public double ThermalVelocity => Math.Sqrt(2 * Boltzmann * TemperatureGK * 1e9 / NeutronMass);

    /// <summary>Irradiation time that gives <see cref="Exposure"/> at the chosen density: t = τ / (n_n·v_T).</summary>
    public double DurationSeconds => Exposure * PerCm2InInverseMillibarn / (NeutronDensity * ThermalVelocity);

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!(TemperatureGK is >= 0.1 and <= 0.5))
            errors.Add("Temperature must be between 0.1 and 0.5 GK.");
        if (!(NeutronDensity is >= 1e11 and <= 1e18))
            errors.Add("Neutron density must be between 1e11 and 1e18 cm⁻³.");
        if (!(Exposure is > 0 and <= 100))
            errors.Add("Neutron exposure must be between 0 and 100 mb⁻¹.");
        if (!(MaxZ is >= 30 and <= 83))
            errors.Add("The network must end between Z = 30 and Z = 83 (α decay beyond Bi is not modelled).");
        if (!(TimeSteps is >= 50 and <= 1_000_000))
            errors.Add("Time steps must be between 50 and 1,000,000.");
        if (!(DecayYears is >= 0 and <= 1e12))
            errors.Add("Decay time must be between 0 and 10¹² years.");
        return errors;
    }
}
