# AstroNucleaus

AstroNucleaus is a Windows desktop application (WPF, .NET 10) for nuclear astrophysics. It does two things:

1. **Evaluated nuclear data.** It browses, downloads and parses ENDF-6 libraries (ENDF/B-VIII.0, ENDF/B-VII.1 and
   the IAEA collection) and shows their materials, sections and cross sections.
2. **Neutron-capture nucleosynthesis.** It runs one-zone network calculations of the **s-process** (slow),
   **i-process** (intermediate) and **r-process** (rapid), and of the **Pb–Bi–Po cycle** that ends the s-process.
   Results can be compared with published calculations and with the solar system abundances.

All nuclear data is downloaded from public sources on first use and cached on disk. After that the app works
offline.

---

## Contents

- [Features](#features)
- [Getting started](#getting-started)
- [Physics models](#physics-models)
  - [s-process](#s-process-weak-component-massive-stars)
  - [i-process](#i-process)
  - [r-process](#r-process)
  - [Pb–Bi–Po cycle](#pbbipo-cycle)
- [Comparison with reference data](#comparison-with-reference-data)
- [Plots and interaction](#plots-and-interaction)
- [Nuclear data sources](#nuclear-data-sources)
- [Architecture](#architecture)
- [Tests](#tests)
- [Limitations](#limitations)
- [References](#references)
- [License](#license)

---

## Features

The sidebar has one page for each part of the application:

| Page | What it does |
|------|--------------|
| **ENDF Browser** | Lists the evaluations of a library, grouped by element. Downloads a file, parses it and shows its materials, sections (MF/MT) and tabulated cross sections on an interactive plot. |
| **s-Process** | Weak s-process in the convective He-burning core of a massive star. Shows abundance tables, an abundance plot, a nuclide-chart animation and a comparison with reference data. |
| **i-Process** | Intermediate neutron-capture process at constant temperature and neutron density, up to a chosen neutron exposure. |
| **r-Process** | Classical r-process: a full (n,γ)/(γ,n)/β⁻ network at constant T and n_n, then freeze-out and decay. |
| **Pb–Bi–Po Cycle** | Irradiation of ²⁰⁶Pb at kT = 30 keV, showing how the s-process cycles between Pb, Bi and Po. |
| **Libraries** | Data sources (NNDC, IAEA), their libraries and sub-libraries. The selection is shared with the ENDF Browser. |
| **Materials** | Materials of the loaded ENDF file. Double-click one to open it in the browser. |
| **Settings** | Download cache folder and its contents, User-Agent, request timeout, IAEA address, NNDC libraries. |
| **About** | Version and credits. |

Long calculations report their progress in the status bar and can be cancelled.

---

## Getting started

### Requirements

- Windows 10 or 11 (WPF; the Fluent theme looks best on Windows 11)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Internet access the first time each data set is used

### Build and run

```powershell
git clone <repository-url>
cd astro-nr
dotnet build AstroNucleaus.slnx
dotnet run --project src/AstroNucleaus.Wpf
```

Build output goes to `.artifacts/` (`bin`, `obj`, `publish` per project), as set in `Directory.Build.props`.
NuGet versions are managed centrally in `Directory.Packages.props`.

### Run the tests

```powershell
dotnet test AstroNucleaus.slnx
```

### First calculation

1. Open **s-Process**, keep the defaults (25 M☉, T = 0.30 GK, Z = 0.014) and press **Run calculation**.
2. On first use the app downloads the NNDC MACS tables, the ENDF/B-VIII.0 decay sub-library and the KADoNiS table
   into the cache. Later runs use the cached files.
3. Look at the results on the **Abundances** tab. Then open the **Compare** tab, press **Add…** and load a file from
   `data/reference/` (for example `The2007_25N_core-He.csv`) to overlay a published calculation.

The i- and r-process pages need the REACLIB library and the AME2020/NUBASE2020 mass tables. Each page has a button
that downloads them.

---

## Physics models

All models are **one-zone**: one homogeneous zone with given (or simply parametrised) conditions. They are meant for
teaching, exploring parameters and comparing nuclear data sets, not to replace a stellar evolution code.

### s-process (weak component, massive stars)

`Domain/SProcess/SProcessCalculator.cs`, `StellarCoreModel.cs`

The weak s-process runs in the convective He-burning core of massive stars (M ≳ 10 M☉) and makes most of the
s-only isotopes between Fe and Sr.

- **Neutron source.** ²²Ne(α,n)²⁵Mg only becomes efficient at the higher temperatures near the end of core He burning.
  The run therefore covers the last phase, from a central He mass fraction `HeliumAtOnset` (default 0.1) down to zero,
  at a constant average temperature. Helium is used up linearly in time at the average rate of the whole He-burning
  phase. Burnt helium becomes ¹²C and ¹⁶O (`CarbonFractionOfAsh`), and the ash of earlier burning is there from the
  start. ²²Ne is destroyed by ²²Ne(α,n)²⁵Mg and ²²Ne(α,γ)²⁶Mg (REACLIB, Longland et al. 2012).
- **Neutron density.** Neutrons live much shorter than a time step, so their density follows from the balance of
  production and capture:

  ```
  n_n = ρ · Y(α) · Y(²²Ne) · N_A⟨σv⟩(α,n) / ( v_T · Σ Yᵢ σᵢ )
  ```

  Here σᵢ are the Maxwellian-averaged capture cross sections (MACS) at kT of every network nucleus and of the light
  **neutron poisons** (¹²C, ¹⁶O, ²⁰,²²Ne, ²⁴⁻²⁶Mg). Each nucleus then captures at the rate n_n·v_T·σᵢ.
- **Seed.** ⁵⁶Fe only, or all stable isotopes from Fe to Bi in solar proportions (Grevesse & Noels 1993 /
  Anders & Grevesse 1989), scaled to the ⁵⁶Fe seed.
- **Initial composition** (`StellarCoreModel`), scaled from the Asplund et al. 2009 photosphere: all CNO is in ²²Ne,
  X(²²Ne) ≈ 1.0·Z, X(Fe) ≈ 0.097·Z (91.75 % ⁵⁶Fe), X(Ne) ≈ 0.095·Z, X(Mg) ≈ 0.053·Z.
- **Core density and duration** are rough power laws in the stellar mass: ρ ≈ 1500·(M/15)^-0.8 g/cm³ and
  t ≈ 1.9 Myr·(M/15)^-1.6. Both can be overridden with values from your own stellar model.
- **Branch points.** β⁻ and electron-capture rates depend on temperature and electron density where stellar rates are
  tabulated (Takahashi & Yokoi 1987). Elsewhere laboratory half-lives are used. After the run, short-lived nuclei
  decay with laboratory rates.
- **Isomers.** ⁸⁴Kr(n,γ) to the short-lived ⁸⁵Kr^m is split between the ground state and the isomer's decay products.
- **Network size.** From Fe up to `MaxZ` between 30 and 84. With Z = 84, ²¹⁰Po α decay back to ²⁰⁶Pb closes the
  Pb–Bi cycle.
- **MACS library.** Choose between
  - **KADoNiS**: recommended, mostly measured values (Dillmann et al.). Nuclides that KADoNiS lacks keep the
    ENDF/EAF values.
  - **ENDF/B-VII.1 + EAF-2010**: MACS computed by NNDC (Pritychenko & Mughabghab 2012).

| Parameter | Default | Valid range |
|-----------|---------|-------------|
| Stellar mass (M☉) | 25 | — |
| Average temperature (GK) | 0.30 | typically 0.2–0.35 |
| Metallicity Z | 0.014 | — |
| C fraction of the He ash | 0.3 | 0–1 |
| He mass fraction at onset | 0.1 | 0–1 |
| Heaviest element `MaxZ` | 42 (Mo) | 30–84 |
| Initial heavy nuclei | solar mix | ⁵⁶Fe only / solar |
| Stellar decay rates | on | on / off |
| Isomeric captures | on | on / off |
| MACS library | KADoNiS | KADoNiS / ENDF-EAF |
| Time steps | 2000 (more are added at high flux) | 50–1 000 000 |

**Not included:** isomers other than ⁸⁵Kr, neutron recycling through ¹⁶O(n,γ)¹⁷O(α,n), and convective mixing with
other zones.

### i-process

`Domain/IProcess/IProcessCalculator.cs`

The intermediate process (Cowan & Rose 1977) runs at n_n ≈ 10¹³–10¹⁵ cm⁻³. At these densities neutron captures
compete with β decays that take minutes to days, so the reaction path runs a few mass units off stability.

- It uses the same REACLIB network as the r-process (`IsotopeChainNetwork`): (n,γ), β⁻ decay with delayed neutrons,
  and (γ,n), which hardly matters at these temperatures.
- The zone is irradiated at constant T and n_n until the exposure **τ = n_n · v_T · t** (mb⁻¹) is reached. The
  duration follows from t = τ / (n_n·v_T) with v_T = √(2kT/m_n). Then the neutron reactions stop and the products
  β⁻-decay for the decay time (default 10¹⁰ yr, as in an old metal-poor star).
- The seed is ⁵⁶Fe only or the solar mix. Abundances are normalised to the initial ⁵⁶Fe, so they do not depend on the
  metallicity.

| Parameter | Default | Valid range |
|-----------|---------|-------------|
| Temperature (GK) | 0.2 | 0.1–0.5 |
| Neutron density (cm⁻³) | 10¹⁴ | 10¹¹–10¹⁸ |
| Exposure τ (mb⁻¹) | 2 | 0–100 |
| Initial heavy nuclei | solar mix | ⁵⁶Fe / solar |
| `MaxZ` | 83 (Bi) | — |
| Time steps | 2000 | — |
| Decay time (yr) | 10¹⁰ | — |

**Not included:** the neutron source itself (proton ingestion, ¹³C(α,n)), a changing n_n, mixing and dilution,
light-element poisons, β⁺/EC and α decay, isomers, and stellar enhancement of β decays.

### r-process

`Domain/RProcess/RProcessCalculator.cs`

This is the classical r-process: a full reaction network at constant temperature and neutron density, starting from
a ⁵⁶Fe seed.

- Neutron capture at λ(n,γ) = n_n·⟨σv⟩ (REACLIB), and β⁻ decay with delayed neutron emission (REACLIB weak rates).
- Photodisintegration λ(γ,n) from detailed balance with the neutron separation energy S_n, taken from the masses:

  ```
  λ(γ,n)(Z,A) = 9.8686e9 · T9^{3/2} · (2·g(Z,A−1)/g(Z,A)) · ((A−1)/A)^{3/2}
                · exp(−11.6045·S_n/T9) · N_A⟨σv⟩(n,γ)(Z,A−1)
  ```

  Here g = 2J+1 of the ground state (from NUBASE2020). Masses come from AME2020. A theoretical table (FRDM2012,
  HFB-24, …; lines `Z A mass-excess(MeV)`) can fill in nuclides that AME2020 does not list. Where a mass is still
  missing, the REACLIB reverse rate is used.
- **Freeze-out:** after the irradiation the neutron reactions stop at once and the products decay for `DecayYears`
  (default 10⁹ yr).

| Parameter | Default | Valid range |
|-----------|---------|-------------|
| Temperature (GK) | 1.2 | 0.1–5 (typically 1–1.5) |
| Neutron density (cm⁻³) | 10²⁴ | 10¹⁰–10³⁴ (typically 10²⁰–10²⁸) |
| Duration (s) | 1.5 | typically 1–3 |
| `MaxZ` | 92 | — |
| Time steps | 1000 | — |
| Decay after freeze-out (yr) | 10⁹ | — |

**Not included:** fission (matter that decays beyond `MaxZ` is counted as lost), α decay, β⁺/EC, charged-particle
reactions, recapture of delayed neutrons, and the change of T and n_n during the expansion.

### Pb–Bi–Po cycle

`Domain/LeadCycle/LeadCycleCalculator.cs`, `ClosedLeadCycle.cs`, `Cram16.cs`

Past ²⁰⁹Bi the s-process cannot go further: ²¹⁰Bi β⁻-decays to ²¹⁰Po, which α-decays back to ²⁰⁶Pb. The page models
this end point.

- Pure ²⁰⁶Pb is irradiated at kT = 30 keV with a constant neutron flux φ = n_n·v_T. The network has 60 nuclides with
  (n,γ), α and β⁻ transitions, given by the Bateman equations dN/dt = A·N.
- The equations are solved exactly for any step length with **CRAM-16**, the Chebyshev rational approximation in
  incomplete partial-fraction form (Pusa 2016).
- The output shows abundances against exposure, the leakage out of the network, the branching probability
  φσ/(φσ + λ) at each branch point, the flux at which capture and decay are equally likely, and a check of ²¹⁰Po
  against its equilibrium value λ(²¹⁰Bi)N(²¹⁰Bi)/(λ(²¹⁰Po) + φσ(²¹⁰Po)).
- A reduced **closed four-nuclide cycle** ²⁰⁶Pb → ²⁰⁷Pb → ²⁰⁸Pb → ²⁰⁹Bi → ²⁰⁶Pb gives the analytic limit
  Nᵢ/ΣN = (1/σᵢ)/Σ(1/σ), for the classical and the ENDF/B-VII.1 cross sections.
- A flux scan (10¹⁴ … 10²⁸ cm⁻² s⁻¹, run in parallel) shows how the end products change with the flux.
- Cross-section sets: **EAF-2010**, or EAF-2010 with the branching-point values quoted in *Galaxies* 14, 46 (2026)
  (²⁰⁹Pb 3.63 mb, ²¹⁰Bi 112 mb, ²¹⁰Po 8.57 mb).

| Parameter | Default | Valid range |
|-----------|---------|-------------|
| Neutron flux φ (cm⁻² s⁻¹) | 10²⁰ | 10¹⁰–10³⁰ |
| Final exposure (mb⁻¹) | 30 (one turn of the cycle ≈ 2 mb⁻¹) | 0.01–1000 |
| Output time points | 240 (logarithmic) | 20–5000 |

---

## Comparison with reference data

The s-process page can overlay data from other studies on the calculation.

**Scales** (`Domain/Comparison/AbundanceComparison.cs`):

| Scale | Meaning | Reference must be |
|-------|---------|-------------------|
| Relative to ⁵⁶Fe | Y / Y₀(⁵⁶Fe) | in the same unit |
| Mass fraction | X | mass fractions |
| Normalised to an isotope | Yᵢ / Y_ref (mass fractions are converted with X/A) | any unit; compares the shape |

**Isotopes or elements.** With **By element**, the x axis becomes the proton number Z and the isotopes of each element
are summed (`ElementAbundance`).

For every reference point the readout shows the ratio *this work / reference* and its value in dex. The comparison
panel also gives the mean absolute and RMS deviation in dex, and each dataset links to its paper (`url`, DOI or arXiv ID).

### Bundled datasets (`data/reference/`)

- The, El Eid & Meyer 2007: 15, 20, 25, 30 M☉ (and 25C, 25K), end of core He burning
- Frischknecht et al. 2016: A25s0, A25s4 (rotating)
- Pignatari et al. 2010: models 1 and 2
- Raiteri et al. 1991: 25 M☉
- Asplund et al. 2021: proto-solar composition
- Prantzos et al. 2020: solar s-process and r-process parts

Sources, conversions and recommended scales for each file are in
[`data/reference/README.md`](data/reference/README.md).

### Importing your own data

Use **Compare → Add…** (or **Add reference data…** on the Abundances tab) to import `.csv`, `.txt`, `.dat` or `.tsv` files. Header lines starting with `#` set the
metadata, and every other line holds an isotope and a number:

```text
# name: The+ 2007, 15 Msun (15N), end of core He
# quantity: mass fraction          (or: Y/Y0(Fe56) | number)
# source: The, El Eid & Meyer 2007, ApJ 655, 1058, Table 4
# url: https://doi.org/10.1086/509753     (also: link:, doi:)
isotope, X
Fe-58, 3.451E-04
Co-59, 7.855E-05
62Ni, 3.106E-05
```

Isotopes may be written `Fe-58`, `Fe58`, `58Fe` or `58-Fe`. Fortran exponents (`1.0D-05`) are accepted.
A value of 0 means "given as zero", which counts in element sums but is not plotted. Imported datasets are stored
in `{cache}/references/references.json` and reloaded at startup.

---

## Plots and interaction

**Abundance plot** (`Wpf/Controls/AbundancePlot.cs`)

- Log-scale abundance against mass number A, or against Z with **By element**.
- The calculation is drawn per element: connected isotopes, with filled markers for stable and open markers for
  unstable nuclei. Reference data uses the same colour per element, a separate marker shape per dataset, and dashed
  lines.
- **Mouse wheel**: zoom around the cursor. **Shift + wheel** zooms only the A axis, **Ctrl + wheel** only the abundance
  axis. **Drag** pans, and **double-click** returns to the automatic range.
- Toggles for points, connecting lines and the calculation itself.
- Hovering shows the values and, for reference points, the ratio to this work.

**Nuclide chart and playback** (`Wpf/Controls/NuclideChartPlot.cs`, `NuclidePlaybackViewModel.cs`)

- Heatmap on the chart of nuclides (N horizontally, Z vertically). Stable nuclei are outlined and the magic numbers
  28, 50, 82, 126 are marked.
- Playback of the time evolution with a selectable pace (time, log time, neutron exposure or burning phases).
- Optional **flow arrows** for (n,γ), β⁻ and α. Arrow width grows with the logarithm of the current flow, and flows
  below 10⁻³ of the largest are hidden.
- Large cells show the mass number and the abundance.

**Other plots**: `LogXPlot` (abundances against exposure on the Pb–Bi–Po page), `MassChainPlot` (i- and r-process
abundances by mass number) and `CrossSectionPlot` (ENDF Browser).

---

## Nuclear data sources

Everything is downloaded on demand into the cache folder (default
`%LOCALAPPDATA%\AstroNucleaus\endf`, shown and changeable on the **Settings** page). The addresses are defined in
`src/AstroNucleaus.Infrastructure/Endf/EndfOptions.cs`.

| Data | Used for | Source |
|------|----------|--------|
| ENDF/B-VIII.0, ENDF/B-VII.1 sub-libraries | ENDF Browser | NNDC, `https://www.nndc.bnl.gov/endf-b8.0/zips/…`, `…/endf-b7.1/zips/…` |
| IAEA ENDF collection | ENDF Browser | `https://www-nds.iaea.org/public/download-endf/` |
| MACS from ENDF/B-VII.1 + EAF-2010 | s-process | NNDC, `https://www.nndc.bnl.gov/astro/ENDFB71-EAF2010.zip` |
| KADoNiS recommended MACS (5–100 keV) | s-process | `https://exp-astro.de/kadonis1.0/maketable.php?type=macs` |
| ENDF/B-VIII.0 decay sub-library | s-process half-lives, decay modes and isomers | NNDC, `ENDF-B-VIII.0_decay.zip` |
| JINA REACLIB (snapshot 2025-03-30) | i-/r-process rates, ²²Ne(α,n), ²²Ne(α,γ) | pynucastro on GitHub (the REACLIB site blocks automated downloads) |
| AME2020 masses | r-process S_n | IAEA AMDC, `mass_1.mas20.txt` |
| NUBASE2020 | ground-state spins | IAEA AMDC, `nubase_4.mas20.txt` |
| Stellar β/EC rates (Takahashi & Yokoi 1987) | s-process branch points | built in (`Infrastructure/SProcess/StellarDecayTable.cs`) |
| Solar composition (GN93 / AG89) | s- and i-process seed | built in (`Domain/SProcess/SolarComposition.cs`) |

---

## Architecture

The solution (`AstroNucleaus.slnx`) follows Clean Architecture. Dependencies point inwards only:

```
Wpf ──► Application ──► Domain
 │            ▲
 └──► Infrastructure
```

```
src/
├── AstroNucleaus.Domain/          Pure model, no I/O
│   ├── Endf/                      ENDF-6 entities: tapes, materials, sections, TAB1 functions, interpolation laws
│   ├── SProcess/                  Nuclide, MACS, decays, capture network, stellar core model, s-process calculator
│   ├── IProcess/                  i-process parameters, calculator, result
│   ├── RProcess/                  Isotope-chain REACLIB network, r-process calculator
│   ├── LeadCycle/                 Pb–Bi–Po network, closed-cycle limit, CRAM-16 solver
│   └── Comparison/                Reference datasets, scales, statistics, literature links
├── AstroNucleaus.Application/     Use cases and ports
│   ├── Endf/                      Library catalog and download services
│   ├── SProcess/, IProcess/, RProcess/   Services that load and cache data, then run the calculators
│   └── Comparison/                Reference data store interface
├── AstroNucleaus.Infrastructure/  Adapters
│   ├── Endf/Download/             NNDC/IAEA catalogs, HTTP downloader, remote zip reading
│   ├── Endf/Parsing/              ENDF-6 fixed-format record reader and parser
│   ├── SProcess/                  NNDC MACS, KADoNiS and decay parsers, stellar decay table
│   ├── RProcess/                  REACLIB and mass-table parsers
│   └── Comparison/                CSV reference parser, JSON store
└── AstroNucleaus.Wpf/             MVVM user interface
    ├── Views/                     XAML pages (one per sidebar entry)
    ├── ViewModels/                CommunityToolkit.Mvvm view models
    ├── Controls/                  Custom-drawn plots (abundance, nuclide chart, cross sections, log-x)
    ├── Converters/, Services/, Themes/
    └── App.xaml.cs                Generic Host and dependency injection setup
```

**Technology:** .NET 10, C# (latest), nullable reference types, WPF with the Windows 11 Fluent theme,
CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting/DependencyInjection/Http. Plots are drawn directly with
`DrawingContext`, without a charting library.

**Extending.** To add a data source, implement the Application interface (for example `ISProcessDataSource`) in
Infrastructure and register it in `DependencyInjection.cs`. To add a page, add an `AppPage` value, a view model, a
view, and register them in `App.xaml.cs` and `ShellViewModel`.

---

## Tests

There are three xUnit projects under `tests/`:

- `AstroNucleaus.Domain.Tests`: s-, i-, r-process and Pb–Bi–Po calculators, CRAM-16, element sums, comparison
  scales, literature links
- `AstroNucleaus.Application.Tests`: ENDF services
- `AstroNucleaus.Infrastructure.Tests`: ENDF parsing, MACS/KADoNiS/REACLIB/mass-table parsers, reference CSV parsing

```powershell
dotnet test AstroNucleaus.slnx
```

---

## Limitations

- All models are one-zone, with constant (or linearly evolving) conditions and no mixing.
- Core density and He-burning time come from rough scalings, not from a fit to a model grid. For quantitative work,
  enter values from your own stellar model.
- No fission, and only one isomer (⁸⁵Kr) in the s-process.
- Windows only (WPF).

---

## References

- Takahashi K. & Yokoi K. 1987, *At. Data Nucl. Data Tables* 36, 375: stellar β-decay rates
- Anders E. & Grevesse N. 1989, *GCA* 53, 197; Grevesse N. & Noels A. 1993: solar composition
- Asplund M. et al. 2009, *ARA&A* 47, 481; Asplund M., Amarsi A. M. & Grevesse N. 2021, *A&A* 653, A141
- Dillmann I. et al.: KADoNiS, Karlsruhe Astrophysical Database of Nucleosynthesis in Stars
- Pritychenko B. & Mughabghab S. F. 2012: MACS from ENDF/B-VII.1 and EAF-2010
- Cyburt R. H. et al. 2010, *ApJS* 189, 240: JINA REACLIB
- Longland R. et al. 2012: ²²Ne + α rates
- Wang M. et al. 2021, *Chin. Phys. C* 45, 030003 (AME2020); Kondev F. G. et al. 2021, *Chin. Phys. C* 45, 030001 (NUBASE2020)
- Cowan J. J. & Rose W. K. 1977, *ApJ* 212, 149: i-process
- Woosley S. E., Heger A. & Weaver T. A. 2002, *Rev. Mod. Phys.* 74, 1015
- Pusa M. 2016, *Nucl. Sci. Eng.* 182, 297: CRAM
- The L.-S., El Eid M. F. & Meyer B. S. 2007, *ApJ* 655, 1058; Pignatari M. et al. 2010, *ApJ* 710, 1557;
  Frischknecht U. et al. 2016, *MNRAS* 456, 1803; Raiteri C. M. et al. 1991, *ApJ* 367, 228;
  Prantzos N. et al. 2020, *MNRAS* 491, 1832

---

## License

MIT. See [LICENSE.txt](LICENSE.txt).
