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

The stars start with the full solar composition at Z ≈ 0.02. Compare on **Normalised to an isotope**
(for example ⁵⁸Fe), or run the app with Z = 0.02.

## Solar system abundances

`Solar_Asplund2021_protosolar.csv`: proto-solar (birth of the Sun) isotopic composition from Fe to Bi,
M. Asplund, A. M. Amarsi & N. Grevesse 2021, A&A 653, A141, Table B.1
([arXiv:2105.01661](https://arxiv.org/abs/2105.01661)). The table gives log ε per isotope (H = 12, photospheric and
CI-chondrite values, corrected for diffusion and radioactive decay); mass fractions are 10^log ε · A / Σ over all
isotopes, which reproduces the paper's X = 0.7121, Y = 0.2725, Z = 0.0154 to within 0.0004.

Compare on **Mass fraction X** (best with **By element**): the app's default star (Z = 0.014, solar mix) starts with
almost the same ⁵⁶Fe (1.25·10⁻³ vs 1.23·10⁻³), so this work / solar is the production factor of each element.

### Solar s- and r-process parts

`Solar_s-process_Prantzos2020.csv` and `Solar_r-process_Prantzos2020.csv`: the proto-solar mass fractions above split
into the parts made by the s and r processes, with the isotopic s/r fractions of N. Prantzos, C. Abia, S. Cristallo,
M. Limongi & A. Chieffi 2020, MNRAS 491, 1832, Table 3, "This work" columns
([arXiv:1911.02545](https://arxiv.org/abs/1911.02545)). X_s = f_s · X☉ and X_r = f_r · X☉, from Ga (Z = 31) to Bi;
Fe–Zn are not split. The 35 p-only isotopes (⁷⁴Se, ⁷⁸Kr, ⁸⁴Sr, ⁹²,⁹⁴Mo, … ¹⁹⁶Hg) are written as 0, so that element sums
in the "By element" view still count them as given. s + r + p = solar for every isotope.

## Other 25 M☉ calculations, end of core He burning

Production factors X/X_ini of 25 M☉ models after central He exhaustion, from the comparison table of
U. Frischknecht, R. Hirschi, M. Pignatari et al. 2016, MNRAS 456, 1803, Table 5
([arXiv:1511.05730](https://arxiv.org/abs/1511.05730)), converted to mass fractions as above.

| File | Model | Original paper |
|------|-------|----------------|
| `Frischknecht2016_A25s0_core-He.csv` | A25s0, no rotation (GENEC) | Frischknecht et al. 2016 |
| `Frischknecht2016_A25s4_core-He.csv` | A25s4, v/v_crit = 0.4 (GENEC) | Frischknecht et al. 2016 |
| `Pignatari2010_model1_core-He.csv` | Pi10-1 | Pignatari et al. 2010, ApJ 710, 1557 ([doi](https://doi.org/10.1088/0004-637X/710/2/1557)) |
| `Pignatari2010_model2_core-He.csv` | Pi10-2 | Pignatari et al. 2010 |
| `The2007_25K_core-He.csv` | 25K | The, El Eid & Meyer 2007 |
| `Raiteri1991_25Msun_core-He.csv` | Ra91a | Raiteri et al. 1991, ApJ 367, 228 ([ADS](https://ui.adsabs.harvard.edu/abs/1991ApJ...367..228R/abstract)) |

Entries printed as 0.0 or missing ("…") in the table are left out. The Frischknecht models start from
Asplund et al. 2005 at Z = 0.014 (iron-group and heavier elements roughly 15 % lower than GN93), so their
absolute mass fractions here are slightly too high; the shape is unaffected — use the normalised scale.
None of these tables includes Fe or Ni, so normalise to an isotope such as ⁷⁰Ge or ⁸⁶Sr.
