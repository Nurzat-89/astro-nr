# Reference s-process abundances

Files for **s-Process → Compare → Add…** (or "Add reference data…" on the Abundances tab).

## The, El Eid & Meyer 2007 — end of core He burning

`The2007_<model>_core-He.csv`: weak s-process in the convective He core of solar-metallicity massive stars,
L.-S. The, M. F. El Eid & B. S. Meyer 2007, ApJ 655, 1058,
[arXiv:astro-ph/0609788](https://arxiv.org/abs/astro-ph/0609788).

| File | Model | Paper table | ²²Ne(α,n) rate |
|------|-------|-------------|----------------|
| `The2007_15N_core-He.csv` | 15 M☉ | 4 | Jaeger et al. 2001 |
| `The2007_20N_core-He.csv` | 20 M☉ | 4 | Jaeger et al. 2001 |
| `The2007_25N_core-He.csv` | 25 M☉ | 4 | Jaeger et al. 2001 |
| `The2007_30N_core-He.csv` | 30 M☉ | 4 | Jaeger et al. 2001 |
| `The2007_25C_core-He.csv` | 25 M☉ | 3 | Caughlan & Fowler 1988 |

The paper gives overabundance factors X/X☉ (relative to Anders & Grevesse 1989). They are converted to mass
fractions with X = (X/X☉) · X☉, where X☉ is the Grevesse & Noels 1993 isotopic composition at Z = 0.02
(NuGrid NuPyCEE `yield_tables/iniabu/iniab2.0E-02GN93.ppn`). For Fe and heavier elements GN93 uses the same
meteoritic abundances as AG89. Only isotopes with A ≥ 56 are kept (the app's network starts at the Fe seed).

The stars start with the full solar composition at Z ≈ 0.02, while the app seeds only ⁵⁶Fe. Compare on
**Normalised to an isotope** (for example ⁵⁸Fe), or run the app with Z = 0.02.
