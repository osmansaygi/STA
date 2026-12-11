# Lateral-force-resisting systems and anchorage for light-gauge steel (CFS/LGS) low-rise buildings: connection detailing and seismic capacity design

Scope note: Compared against the Turkish single-storey LGS program. The program uses a "kafes çapraz gözü": a zigzag C-section web truss between doubled end studs, screwed web ends, hold-down to the RC tie beam with M20/M24, bottom-track M12 at ≤1200 mm, optional X flat strap, TBDY R=3 / D=2.
Source access limits: The AISI S400 standard text, ASCE 7 tables (paywalled), Simpson web pages and the TBDY 2018 PDF (certificate error) could not be read directly. The values below come from secondary sources that quote them: the NIST GCR 16-917-38 guide, Structure magazine, the Simpson C-CF-2020 catalogue page, and the Turkish regulation annex PDF. Each item is tagged with its source.

---

## 1. AISI S400 strap-braced walls: capacity design, Ry/Rt, net section, tensioning, symmetry, aspect ratio, R/Ω0/Cd

### Takeaway
AISI S400 treats yielding of the gross section of the strap as the only energy-dissipating mechanism. Everything else must be sized for the strap's expected force R_y·F_y·A_g: chord studs, hold-downs, anchors, strap connections, collectors and the track's horizontal shear transfer. That force need not exceed the Ω0-amplified seismic force. In ASCE 7 the system has R=4, Ω0=2, Cd=3.5, against R=6.5, Ω0=3, Cd=4 for sheathed walls. The new Turkish regulation (in force 1 Jan 2027) gives R=3, D=2 for "sınırlı süneklik" (limited ductility), which matches the program.

### Cited Findings
- ASCE 7 values. CFS bearing-wall systems with strap-braced walls: R = 4, Ω0 = 2, Cd = 3.5. CFS walls sheathed with wood structural panels or steel sheet: R = 6½, Ω0 = 3, Cd = 4. Because of this, base shear for strap-braced walls is noticeably higher. — [NIST GCR 16-917-38, §4 and §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Capacity design principle. Collectors that deliver force to the SFRS, plus chords, hold-downs and anchorages, are designed for the expected strength of the energy-dissipating mechanism, but need not exceed the load effect including Ω0. ASCE 7 does not require collectors to be designed for Ω0 in structures braced entirely by light-frame shear walls, but the stricter S400 rule governs. The capacity-protected elements must use available strength (φRn or Rn/Ω), not nominal strength. Older AISI S213-07 allowed nominal strength for some elements. — [NIST GCR 16-917-38, §4](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Strength equations. Vn = Tn·w/√(h²+w²) (S400 Eq. E3.3.1-1) and Tn = Ag·Fy (Eq. E3.3.1-2). The design example uses Ωv = 1.67 (ASD) and φv = 0.90 (LRFD). Expected strap strength = Ry·Fy·Ag. The design example uses Ry = Rt = 1.1 for Fy = 50 ksi and Fu = 65 ksi steel. Collectors, strap connections, chord studs, other vertical boundary elements and hold-downs/anchorage are all designed for RyFyAg. — [Structure Magazine, "AISI S400-15/S1-16"](https://www.structuremag.org/article/aisi-s400-15-s1-16/)
- Net-section rule, S400 §E3.4.1(a). There are three ways to comply: (1) a welded connection that ensures gross-section yielding; (2) (RtFu)/(RyFy) ≥ 1.2 **and** Rt·An·Fu > Ry·Ag·Fy; (3) gross-section yielding under cyclic load demonstrated by test. Tests show that a reduced strap section away from the ends helps meet this. — [NIST GCR 16-917-38, §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf); [Structure Magazine](https://www.structuremag.org/article/aisi-s400-15-s1-16/)
- Loose straps: S400 requires protection against loose strap bracing, either by pre-tensioning or by an equivalent installation method. — [Structure Magazine](https://www.structuremag.org/article/aisi-s400-15-s1-16/). FRAMECAD also says strap braces must be pre-tensioned to get stiffness and moderate ductility. — [BuildSteel / FRAMECAD](https://buildsteel.org/framing-products/connections/framecad-offers-strategies-for-optimizing-bracing-and-anchoring-in-steel-framing-projects/)
- Single-sided straps cause significant eccentric moment in the chord studs. In a single-sided wall with a high aspect ratio, the chord must be checked for compression plus weak-axis bending plus strong-axis bending, all based on the strap's expected strength. Double-sided strapping is an option. — [NIST GCR 16-917-38, §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Aspect ratio. S213-07 limited strap-braced walls to 2:1. S400 allows higher ratios, but above 1.9:1 the joint fixity at the strap connection produces significant weak-axis moment in the chord studs (Mirzaei et al. 2015). This must be handled by frame analysis using forces derived from the strap's expected strength. Anchorage forces often limit both total strength and aspect ratio. — [NIST GCR 16-917-38, §4 and §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Track and horizontal component. Besides the vertical chord and hold-down forces, the horizontal component of the strap force is a concentrated shear. If it is not transferred straight to the foundation at the strap node, the track must spread it along a designated length in tension or compression, and this needs special detailing. — [NIST GCR 16-917-38, §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Applicability. S400 strap-wall provisions apply in SDC D/E, and in SDC B/C when R ≠ 3. They do not apply in SDC A, or in B/C with R = 3. — [Structure Magazine](https://www.structuremag.org/article/aisi-s400-15-s1-16/)
- Eurocode / European tests (Iuorio et al. 2014, Naples). Twelve full-scale 2400×2700 mm X-strap walls were tested, with straps on both faces and gusset plates of 270–365 mm × 1.5 mm S350. Hold-down to chord: 4 × M16 8.8. Hold-down anchor: M24 8.8. Shear anchors: M8 8.8 @ 300 mm. Design rules used: (1) N_u,Rd(net) ≥ N_pl,Rd; (2) non-dissipative elements ≥ 1.1·γov·R_fy with γov = 1.25; (3) screw shear ≥ 1.2 × bearing/net-section. — [Iuorio et al., Thin-Walled Struct. 85 (2014), accepted manuscript](https://eprints.whiterose.ac.uk/id/eprint/99242/7/Iuorio%20et%20al_TWS_2014.pdf)
- Same study, failure modes and behaviour factor. In every cyclic test the failure was **strap net-section fracture at the screw holes**, at drift above 2.5%. Even straps designed to Eq. 1 broke at the net section, so the authors judged the rule reliable only at low strain. The steel's fu/fy ratio was 1.19–1.23, right at the AISI 1.2 limit. Capacity design rules (Eq. 2 and 3) prevented brittle failure of studs, tracks, connections and anchors. Test-based q: 2.0–2.2 for elastically designed walls (AISI conventional q = 1.6 is conservative); 2.5–3.0 at 1.5% drift for dissipative walls; Ro = 1.4–1.6. — [Iuorio et al. 2014](https://eprints.whiterose.ac.uk/id/eprint/99242/7/Iuorio%20et%20al_TWS_2014.pdf)
- New Turkish regulation, Table 1.2. "Sınırlı süneklik" (limited ductility): BYS 7 m in DTS 1–2 and 10.5 m in DTS 3–4, R = 3, D = 2. "Yüksek süneklik" (high ductility): R = 4, D = 2. Modular and hybrid (high ductility only): R = 4, D = 2. Limited ductility covers buildings where all seismic load is carried by braced panels or gypsum-sheathed panels. High ductility means all seismic load is carried by screwed/bolted structural OSB, plywood or steel-sheet sheathed panels. When several panel types are combined, the system ductility is that of the least ductile type. — [Hafif Çelik Binaların Tasarımı İçin Esaslar annex, §1.5 and §3 (PDF, Manisa TSO copy)](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- Status of the Turkish regulation. Published in the Resmî Gazete on 17.05.2026, issue 33256, in force 1/1/2027. Technical provisions are in the annex. — [Lexpera, RG text](https://www.lexpera.com.tr/resmi-gazete/metin/hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslari-hakkinda-yonetmelik-33256). Caveat: the Manisa TSO PDF opens with a "Görüş Formu" (consultation comment form) page, so it may be the **draft** text. The final annex should be checked against Resmî Gazete 33256. IMO also published comments on the draft in Jan 2026. — [IMO görüş](https://www.imo.org.tr/Eklenti/9154,3hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslarina-dair-yonetmelik-taslagi-hkpdf.pdf?0=)

### Inferences
- **Program change, HIGH:** Size the end studs (chords), hold-downs, anchors and web/strap connections for the brace's expected capacity, not for analysis force × D. For straps: Ry·Fy·Ag·cosθ / sinθ components. For the kafes (truss) bay: the yield or buckling capacity of the governing web member. Cap at D(=2)×E, the equivalent of Ω0. The program currently appears to use only D=2 amplification. The S400 rule is "min(expected strength, Ω0·E)". The Turkish text says to apply D in diaphragm design but gives no explicit capacity rule for the vertical system. Use the larger of the two, or at least put both in the report.
- **Program change, HIGH (X-strap option):** Add a check that Rt·An·Fu > Ry·Ag·Fy and (RtFu)/(RyFy) ≥ 1.2, with screw holes deducted from An. For S250GD/S280GD/S320GD/S350GD, nominal Fu/Fy is 1.32/1.29/1.22/1.20 (Turkish annex Table 2.1). S350GD is right at the limit and should be flagged or avoided for straps. A reduced-width strap section or a wider strap end/gusset is recommended.
- **Program change, MEDIUM:** Make double-sided straps the default, or else add eccentric moment to the chord check. Add a pre-tension/tensioner detail note to the drawings.
- **Program change, MEDIUM:** Check the bottom track (or a direct shear anchor) for the horizontal component of the brace force at the brace foot. Generic M12 @ 1200 mm does not ensure transfer at the node. Place extra shear anchors near the bay end studs, or check the track in axial force.
- Ry/Rt for EN 10346 S-GD steels are not in sources I could read. The S400 example uses 1.1 for 50 ksi. Eurocode practice uses γov = 1.25. Using 1.25 in the program would be conservative and consistent with EC8.

### Gaps
- AISI S400 Table A3.2-1 (Ry, Rt by steel grade) could not be read. The standard is paywalled.
- The closed-form deflection equation for strap-braced walls in the S400 commentary was not found verbatim. See §6.
- No EN 1998 provisions specific to CFS walls exist. EC8 has no CFS chapter; the studies use generic CBF rules.

---

## 2. Vertical truss-type / K-braced / zigzag CFS braced panels: recognition and known issues

### Takeaway
No code reviewed (ASCE 7 / AISI S400, nor the new Turkish annex) lists a "zigzag web-truss" CFS wall as a named SFRS with its own R. K-bracing is recognized in industry (FRAMECAD) for stiff panels under *low* lateral loads. Research on K-braced CFS walls flags stud buckling and connection failure as the main brittle risks. The Turkish annex requires braces to be **continuous single members between top and bottom tracks**, connected to both tracks and studs. A zigzag of short web members between nodes appears not to meet that wording.

### Cited Findings
- Turkish annex §6, quoted in substance: lateral capacity requires either sheathing (OSB, plywood, gypsum, steel sheet) or diagonal members. **Diagonal members shall be placed continuous and as a single element between the panel top and bottom tracks, and their ends shall connect to the studs as well as to the tracks (Şekil 6.4).** Panel lateral capacity follows TBDY 2018 Bölüm 10, as "birim yatay yük taşıma kapasitesi" (unit lateral capacity per metre) applied to total panel length per storey. If the panels are modelled per §4.11 instead, the axial forces in the diagonals can be used. — [Turkish annex §6, p.78–79](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- Turkish annex §6, geometry: only full-height panel segments count. **Every load-bearing panel segment must have tension anchors (çekme kuvveti aktarma ankrajı) at its end studs.** Only panels with l ≥ 30 cm and h/l ≤ 4 are counted. For 2 ≤ h/l ≤ 4 the unit shear capacity is multiplied by 2l/h. Load-bearing studs: t ≥ 0.9 mm, web ≥ 70 mm, lip ≥ 9 mm, stud spacing ≤ 625 mm for sheathing to count. Tracks: t ≥ 0.8 mm. If intermediate studs in prefabricated panels are non-structural, treat the system as limited ductility. — [Turkish annex §6, p.76–78](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- Turkish annex §8.1: where axially loaded members' axes do not meet at a common point, eccentricity must be included. — [Turkish annex §8.1, p.89](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- FRAMECAD: K-braces give stiff wall panels and are easy to fit during fabrication. They suit **low lateral loads** but can conflict with insulation and services. Strap braces are cheap and high-capacity but must be pre-tensioned. Sheathed panels give the best capacity and ductility. In high-seismic zones, CFS bracing may produce excessive forces, and steel or concrete walls or hybrids become more practical. — [BuildSteel / FRAMECAD](https://buildsteel.org/framing-products/connections/framecad-offers-strategies-for-optimizing-bracing-and-anchoring-in-steel-framing-projects/)
- Zeynalian, Ronagh & Hatami (2012), JCSR 77:23–31: 12 full-scale 2.4×2.4 m K-braced CFS walls under cyclic loading. The study estimated R and compared it with codes, focusing on avoiding brittle connection failure and stud buckling. The abstract does not give R values. — [Western Sydney Univ. record](https://researchers.westernsydney.edu.au/en/publications/seismic-characteristics-of-k-braced-cold-formed-steel-shear-walls/)
- Knee-braced CFS walls alone were judged insufficient for medium-to-high seismic regions (Zeynalian Dastjerdi & Ronagh, conference paper). Rahimibala et al. (2023, JCSR 203) found that K-bracing combined with steel sheathing outperformed either alone. — summarized in search results for the [Western Sydney K-brace record](https://researchers.westernsydney.edu.au/en/publications/performance-of-k-braced-cold-formed-steel-shear-walls-subjected-t/). Secondary listing only; full texts not read.
- Even in strap walls, high-aspect-ratio panels behave as rigid frames because of joint fixity at the brace connections, which puts weak-axis moment in the chords. — [NIST GCR 16-917-38 §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf). A 900–1800 mm bay at about 2.8–3.0 m height has h/w ≈ 1.6–3.3, mostly above 1.9.

### Inferences
- **Program change, HIGH:** Under the Turkish annex the "kafes çapraz gözü" may not qualify as a "çaprazlı panel" (braced panel), because its diagonals are not single continuous members from track to track. Options:
  - (a) Offer a compliant default: a single continuous C-section diagonal or X straps per bay. Keep the zigzag truss as a "rational analysis / test-based" alternative (§1.4 deneye dayalı tasarım, test-based design) with a warning in the report.
  - (b) Confirm against the final RG 33256 annex text.
- **Program change, HIGH:** Narrow bays (900 mm) at about 2.8 m give h/l ≈ 3.1. The Turkish rule then reduces unit capacity by 2l/h ≈ 0.64, and S400 would require frame analysis with chord weak-axis bending. Apply the 2l/h reduction and flag h/l > 4 as "not counted".
- **Program change, HIGH:** At each zigzag node the web axes meet the chord at an offset, because the web flanges overlap the inner stud and the screw groups sit away from the centroid. Per §8.1, include node eccentricity moment (force × offset) in the end-stud check, in addition to axial compression. Web members in compression must be checked for flexural-torsional buckling of single C sections with screwed end restraint. Effective length factor about 1.0 between nodes unless proven otherwise.
- **Medium:** Ductility in a zigzag truss is uncertain. Compression webs buckle, and the screw groups probably fail before members yield. R=3 (limited ductility) is the right class. Add a screw-group check against the member's expected capacity (EC8-style 1.2 factor) so failure is not in the screws.
- I found no FRAMECAD or Howick engineering document that specifically details "truss walls" with zigzag webs. Their public material discusses K-braces and straps only.

### Gaps
- Howick and NASH (NASH Standard Part 1/2, Australia/NZ) guidance on web-braced or truss walls was not found in accessible form.
- Full R values and failure statistics for K-braced CFS walls (Zeynalian 2012) were not retrieved.
- TBDY 2018 Bölüm 10 "birim yatay yük taşıma kapasitesi" tables could not be read (AFAD PDF certificate error). The values the Turkish annex refers to remain unverified.

---

## 3. Sheathed shear walls (OSB, plywood, steel sheet, cement board), hybrids

### Takeaway
Sheathed walls carry much higher R in ASCE 7 (6.5) and the "yüksek süneklik" class (R=4) in the Turkish annex, but only for structural OSB, plywood or steel sheet. Gypsum-sheathed panels count only as limited ductility, and cement board is not named as a shear-wall sheathing. Combining braced and sheathed panels drops the system to the lower ductility class.

### Cited Findings
- Available strength ranges. Wood structural panel walls: 420–1,848 lb/ft (6.13–26.97 kN/m) one side, doubled for identical sheathing and fasteners on both sides, maximum aspect ratio 4:1. Steel-sheet walls: φvn = 234–1,251 lb/ft (3.41–18.26 kN/m) one side, maximum 4:1. — [NIST GCR 16-917-38 §4](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- S400 tabulates WSP and steel-sheet strengths at 2:1. Up to 4:1 is allowed for some assemblies with the Eq. E2.3.1.1-2 reduction. Steel sheet 0.018–0.033 in (0.46–0.84 mm) per Table E2.3-1. Expected strength of sheathed walls = 1.8 × nominal (ΩE). — [NIST GCR 16-917-38 §4.1–4.2](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf); [Structure Magazine](https://www.structuremag.org/article/aisi-s400-15-s1-16/)
- With different sheathing on the two faces, the strengths are not additive. Use the larger of (weaker side × 2) and (stronger side alone). — [NIST GCR 16-917-38 §4.1](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- All panel edges must be on framing or blocking. Flat strap of at least 0.033 in (0.84 mm) is acceptable as panel blocking but gives no rotational restraint to studs. Type II walls need uplift anchorage along their length equal to the unit shear. — [NIST GCR 16-917-38 §4.1](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Measured drift capacity (test database). OSB walls: mean drift limit 3% (range 2–6%, 77 tests). Strap-braced walls: average drift at peak about 4½%, maximum about 5½% (77 tests). Steel sheet: 2% / 3% (177 tests). — [NIST GCR 16-917-38 §6, Table 6-1](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Turkish annex §8.2, sheathed panel screws: edge studs ≤ 200 mm, field studs ≤ 300 mm, ≥ 10 mm edge distance. Screw length ≥ 2t_stud + 10 mm for steel-to-steel, and ≥ t_sheathing + 2t_stud + 10 mm for sheathing, with ≥ 3 threads beyond the far sheet. General: spacing ≥ 3d, edge ≥ 1.5d, screw φ = 0.55. AISI-type equations: Pns1 = 4.2√(t2³d)Fu2, Pns2 = 2.7t1dFu1, Pns3 = 2.7t2dFu2. Pull-over Pnov = 1.5t1dwFu1 with dw ≤ 13 mm used and washer ≥ 1.3 mm. Pull-out Pnot = 0.77t2^1.18·d·Fu2. — [Turkish annex §8.2](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- Turkish annex §4.11: a steel-sheet sheathing panel can be modelled as an equivalent pin-ended diagonal of width w = 25000·ts²/s (mm), where ts is sheet thickness and s is screw spacing. — [Turkish annex §4.11](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- Turkish annex: for buildings above 10.5 m, all load-bearing studs must be t ≥ 2 mm. — [Turkish annex §6](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)

### Inferences
- **Program change, MEDIUM:** Add a "sheathed panel (OSB/plywood/steel sheet)" option. R=4 under the Turkish annex lowers base shear by 25% relative to R=3, and capacity is distributed along the wall, so hold-downs are needed only at segment ends. Do not let the program combine kafes/strap bays with sheathed panels at R=4. A combined system must use R=3.
- **Low:** Cement board and gypsum should not be counted as high-ductility sheathing. Gypsum puts the system in limited ductility, and cement board is unlisted. Keep them non-structural unless test data exist.
- **Medium:** Enforce the 625 mm maximum stud spacing in any wall where sheathing is counted, and screw spacing ≤ 200/300 mm.

### Gaps
- S400 Table E2.3-1 numeric values (per-foot strength by screw spacing) were not read.
- TBDY Bölüm 10 unit capacity values for OSB or gypsum panels were not verified.

---

## 4. Hold-downs and anchors to concrete: products, capacities, ACI 318 Ch.17 / TS EN 1992-4, track anchors and washers

### Takeaway
Bracket hold-downs (Simpson S/HDU) reach about 10–13 kip (44–58 kN) ASD on doubled 54-mil studs with 5/8"–7/8" (M16–M22) rods and #14 screws. Anchor design to concrete is the designer's job and often governs. The Turkish annex requires a tension anchor at every panel end stud, used as a **two-sided connection**, with embedded anchors checked to **TS EN 1992-4** (not ACI 318). It also requires plate washers welded over enlarged anchor holes.

### Cited Findings
- Simpson S/HDU (C-CF-2020 p.169), 118 mil (10 ga) body, #14 self-drilling screws, no anchor washer required. ASD tension values:
  - S/HDU4: 5/8" rod, 6 #14 screws. 2–33 mil: 2,320 lb; 2–43: 3,825; 2–54: 3,970.
  - S/HDU6: 5/8" rod, 12 #14 screws. 4,895 / 6,125 / 6,125 lb.
  - S/HDU9: 7/8" rod, 18 #14 screws. 6,965 / 9,255 / 9,990 lb.
  - S/HDU11: 7/8" rod, 27 #14 screws. Up to 12,175 lb on 2–54 mil with a heavy hex nut.
  - Deflection at ASD load: 0.093–0.125 in. This includes fastener slip, hold-down deformation and rod elongation for hold-downs up to 4" above concrete. Hold-downs may be raised up to 18" with no load reduction if the extra rod stretch is counted.
  - "Nominal tension" column (e.g. S/HDU9 on 2–54 mil: 24,480 lb) is for AISI S213 C5. That clause requires hold-down nominal strength ≥ the lesser of the amplified seismic load and the maximum force the system can deliver.
  - Notes: the designer specifies anchor material, embedment and configuration, and some tabulated loads exceed A36/A307 rod strength. Loads assume a minimum stud thickness; stud design is by the specifier.
  — [Simpson S/HDU load table, C-CF-2020 (PDF copy)](https://www.fastenersplus.com/cdn/shop/files/SHDU-Load_Tables.pdf); [Simpson S/HDU product page](https://www.strongtie.com/holdownsandtensionties_coldformedsteelconstruction/s.hdu_holdown/p/s.hdu)
- NIST: size hold-downs and anchors for overstrength or expected strength. The design sequence is: base shear, SFRS layout, strap/sheathing, chords, hold-downs/anchors, shear connections, drift, diaphragm/collectors. — [NIST GCR 16-917-38 §4](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- QA detailing. Bolt holes no larger than d + 1/16" for d ≤ 1/2", and d + 1/8" for larger. Sill and track anchorage is often problematic because of concrete tolerances; with oversized holes, weld washers. Track-to-foundation gap ≤ 1/16" desired (S240 C3.4.3 allows 1/8") for studs and tracks ≥ 54 mil. — [NIST GCR 16-917-38 §9](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Example of track bearing governing: a 5/8" anchor bolt in a 54-mil track has about 1,860 lb allowable bearing (Ellis, Structure magazine). The search result quoted this; the full article returned 404. — search snippet of [Structure Magazine, Ellis](https://www.structuremag.org/wp-content/uploads/C-CodesStandards-Ellis-Aug121.pdf) (unverified in full text)
- Simpson bearing plates: give more bearing than cut washers. In shear walls, place the plate washer edge within 1/2" of the sheathed edge of the track. — [Simpson BP/LBP bearing plates](https://www.fastenersplus.com/cdn/shop/files/BP_LBP_RP6_BearingPlates.pdf) (search snippet)
- Turkish annex §9.2:
  - Tension anchors (hold-downs) fix end and corner studs to the foundation. They are aligned with the end studs and **"İki taraflı bağlantı olarak kullanılmalıdır"** (used as a two-sided connection).
  - Checks required: (a) capacity > tension; (b) anchor force under lateral moment; (c) tension and pull-out of embedded anchors per **TS EN 1992-4**; (d) bolt and screw shear/tension.
  - Shear anchors are provided in numbers sufficient for the shear force.
  - Anchors must be steel to TS EN ISO 898-1. Post-installed chemical anchors must comply with TS EN 1992-4 and ETAG 001. Failure modes to check: steel, concrete cone, pull-out, splitting, pry-out, combined. Edge distances and spacings per TS EN 1992-4 / EOTA.
  - Foundations: raft or continuous footing. Continuous footings must be interconnected.
  — [Turkish annex §9](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- Turkish annex §8.3: washers under bolt head and nut. Hole sizes (Table 8.1): d < 12 → d+1; 12 ≤ d ≤ 20 → d+2 (oversize d+4); 20 < d ≤ 24 → d+2 (oversize d+6). Larger holes for base-plate anchorage are allowed only with plate washers covering the hole **welded** to the base plate. Bolted rules apply to plies < 4 mm; thicker plies follow ÇYTHYE-2018. — [Turkish annex §8.3](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- European test detail: shear anchors M8 8.8 @ 300 mm, hold-down to chord 4 × M16 8.8, anchor rod M24 8.8. Anchorage-system axial stiffness measured at 15–24 kN/mm. — [Iuorio et al. 2014](https://eprints.whiterose.ac.uk/id/eprint/99242/7/Iuorio%20et%20al_TWS_2014.pdf)

### Inferences
- **Program change, HIGH:** Switch the anchor check reference from ACI 318 Ch.17 to **TS EN 1992-4**, or report both. The method is similar (concrete cone, pull-out, splitting, combined), but the regulation names TS EN 1992-4. Supplementary stirrups ("anchor reinforcement") used when breakout governs map to EN 1992-4 §7.2.1.9, the supplementary reinforcement method. Check the edge distance in the narrow RC tie beam (hatıl): a typical 25–30 cm width gives c ≈ 12.5–15 cm, so splitting/edge breakout may govern for M20–M24 at 300 mm embedment.
- **Program change, HIGH:** Design the hold-down, its screws and the anchor for capacity-design force (expected brace capacity, capped at D·E), not analysis force. Simpson's "nominal tension" column exists for exactly that check.
- **Program change, MEDIUM:** The regulation says "iki taraflı bağlantı" (two-sided connection) for hold-downs. Consider a hold-down screwed to both studs or both flanges, or a symmetric pair, to avoid eccentric tension on a single flange of the doubled end stud. At minimum, check stud-flange eccentricity.
- **Program change, MEDIUM:** Check the bottom track for bolt bearing at each M12 shear anchor: 2.7·t·d·Fu-type bearing for t < 4 mm, plus track tear-out. Thin tracks (0.8–1.2 mm) give low bearing per anchor, so 1200 mm spacing may not deliver the bay shear. Use a square plate washer of about 50×50×5 mm (US practice: 3"×3"×0.229" for sheathed walls) over the track to spread bearing and resist local uplift. The Turkish annex requires welded plate washers if holes are oversized.
- **Program change, LOW:** Include hold-down/anchor elongation, using catalogue deflection or about 15–24 kN/mm stiffness, in the drift calculation.

### Gaps
- Simpson S/HD, S/LTT and S/HDB tables were not read in full. Minimum edge distances for SB/SSTB cast-in anchors were not retrieved.
- The US "3"×3"×0.229" plate washer" requirement appears in IBC/SDPWS for wood sill plates and is common practice. I did not find a primary AISI S240/S400 citation, so treat it as practice, not a CFS code requirement.
- No ACI 318 Ch.17 worked example specific to CFS hold-downs was retrieved.

---

## 5. Collectors, top-track chords, roof/ceiling diaphragms, load path

### Takeaway
S400 does not treat diaphragms as energy-dissipating. Diaphragms and their chords are designed for code forces, but **collectors and their splices are designed for the SFRS expected strength or Ω0 forces**. When diaphragm stiffness is uncertain, analyze both rigid and flexible cases and use the worse. The Turkish annex requires D to be applied in floor/diaphragm design and collectors ("boyuna aktarma elemanları") where needed.

### Cited Findings
- Diaphragms and chords: code loads, no overstrength. Collectors, including connections and splices: expected strength of the SFRS or Ω0. Diaphragms must be classed rigid, semi-rigid or flexible. Because CFS stiffness data are often missing, one approach is to design for the envelope of rigid and flexible. — [NIST GCR 16-917-38 §5](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- CFS-NEES shake-table test: an OSB-on-CFS diaphragm, which ASCE 7 classes as flexible, measured a diaphragm-to-wall deflection ratio of only 0.28, so it behaved essentially rigid. ASCE 7-10 uses ratio > 2 as the flexible threshold. — [NIST GCR 16-917-38 §6.2.4](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Turkish annex §7, diaphragm conditions:
  - (a) apply D from Table 1.2 in seismic design of floors;
  - (b) show by calculation that diaphragm forces reach vertical panels, joists and chords through screws or bolts;
  - (c) provide collectors where needed for diaphragm chord forces;
  - (d) openings ≤ 3% of floor area need no calculation; above that, model as shell and show the load path;
  - (e) minimum joist bearing 40 mm.
  - Roof and floor: stability below the roof sheathing must be ensured by diagonals or added elements. Sheathing-to-steel connections must be detailed for shear transfer, with blocking and cross bracing.
  — [Turkish annex §7](https://www.manisatso.org.tr/UserFiles/dosyalar/hafif_celik_binalarin_tasarim,_hesap_ve_yapim_esaslarina_dair_yonetmelik_8579.pdf)
- S400 WSP diaphragm: strengths are in Table F2.4-1 (blocked or unblocked, sheathing, fastener spacing). Flat-strap blocking goes below the sheathing (§F2.4.1.1). When R > 3, open-front structures have specific limits. — [NIST GCR 16-917-38 §5.1](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- IBC §1705.11.3 calls for periodic special inspection of screws, bolts, anchors and hold-downs in the SFRS. — [NIST GCR 16-917-38 §9](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)

### Inferences
- **Program change, HIGH:** Add a collector / top-track check. Along each braced wall line, the top track (plus any splice) must deliver the line's diaphragm shear into the braced bay. Collector force = (unit diaphragm shear) × (length tributary outside the bay), designed for the capacity-design force (min of expected brace capacity and D·E). Check track splices and the top-track-to-bay connection (screws) as well.
- **Program change, MEDIUM:** The program already runs rigid vs flexible distribution with ±5% torsion. Make the envelope the default, following NIST/CFS-NEES practice, rather than letting the user choose one. Apply D to diaphragm forces as the Turkish annex requires.
- **Medium:** For light steel roofs (trapezoidal sheet or OSB on trusses), add a roof horizontal bracing check (strap X in the roof plane or a sheathing diaphragm) and diaphragm chords at the eaves. Show the load path from the roof to the braced wall top tracks: truss heel to top track screws, and blocking/strap at the gable.
- **Low:** Flag floor/roof openings > 3% of area.

### Gaps
- No numerical guidance was found for trapezoidal-sheet roof diaphragms on CFS trusses beyond the reference to AISI S310.
- The Turkish annex §7 drift/deflection table lists member deflection limits (L/300 etc.), not storey drift limits.

---

## 6. Drift limits and stiffness modelling of strap-braced and braced CFS walls

### Takeaway
S400 computes strap-wall deflection from mechanics: strap axial stretch + chord axial deformation + hold-down/anchor deformation, plus joint-fixity effects above 1.9:1 aspect ratio, using closed-form equations in the S400 commentary. Tests show strap walls reach about 4.5% drift at peak. Code drift limits come from ASCE 7 and TBDY (not found here). Hold-down and anchor deformation is a major part of the total.

### Cited Findings
- Strap-wall deflection must include deformation of straps, chord studs, hold-downs and anchorages. Above 1.9:1, include joint fixity. Closed-form equations are in the S400-15 commentary. — [NIST GCR 16-917-38 §4.3](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- WSP Type I walls: S400 deflection = chord bending + panel shear + hold-down + an empirical nonlinear term. For most walls, the nonlinear term and the hold-down deformations dominate. — [NIST GCR 16-917-38 §4.1](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Iuorio et al. split wall stiffness into Kd (diagonal axial), Kc (chord/frame) and Ka (anchor tension). Measured anchorage-system stiffness was 15–24 kN/mm. Prediction vs test strength agreed within 14%. — [Iuorio et al. 2014](https://eprints.whiterose.ac.uk/id/eprint/99242/7/Iuorio%20et%20al_TWS_2014.pdf)
- Test drift capacities: strap-braced about 4.5% (peak) and 5.5% (max); OSB 2–3%; steel sheet 2–3%. — [NIST GCR 16-917-38 Table 6-1](https://nvlpubs.nist.gov/nistpubs/gcr/2016/NIST.GCR.16-917-38.pdf)
- Simpson S/HDU deflection at ASD load: 0.06–0.125 in (1.5–3.2 mm), including rod stretch for hold-downs up to 4" above concrete. — [Simpson S/HDU table](https://www.fastenersplus.com/cdn/shop/files/SHDU-Load_Tables.pdf)

### Inferences
- **Program change, MEDIUM:** Compute bay lateral stiffness as springs in series:
  - Δ = Δ_web/strap (ΣNi²Li/EAi for the truss, from unit-load virtual work);
  - + Δ_chord (axial, about 2·N_chord·h/(E·A_chord)·h/w);
  - + Δ_holddown·h/w, using the catalogue hold-down deflection at load and the anchor stretch;
  - + Δ_screw slip (screw group slip, for example about 0.5–1 mm per joint at service load, to be confirmed from tests).
  Use this stiffness for the rigid-diaphragm distribution, which the program already does, and for the drift check: δ = Cd-equivalent (TBDY: R/I × δ_elastic) ≤ TBDY limit.
- **Medium:** Without screw slip and hold-down terms, a pure truss model will overestimate stiffness, possibly by a factor of 2–5 judging from the dominance of the nonlinear and hold-down terms in WSP walls. That misallocates load between bays under rigid-diaphragm distribution.

### Gaps
- The exact S400 commentary closed-form equation for strap walls was not retrieved.
- TBDY 2018 storey drift limits for light steel (§4.9 limits of 0.008/0.016·κ, etc.) could not be verified from the primary PDF (certificate error). They need to be checked against the TBDY text.
- No source gave screw-slip values specific to C-section web-to-stud screw groups.
