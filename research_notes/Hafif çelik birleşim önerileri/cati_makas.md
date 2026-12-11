# Roof trusses and roof framing connections in light gauge steel (CFS/LGS): comparison notes for the single-storey program

Program being compared: inline Pratt trusses with C100x50/60 chords (t 1.0–2.5) and C100 webs with swaged ends fitted between the chord flanges. Lips are notched at nodes. Screws go through both faces, and 1.5 mm gussets are added on both faces when a face needs more than 6 screws. Heel height is 250 mm. Truss-to-top-track uses an L60x60x1.5. Hip ends use a double girder truss, with jacks hung on L70x70x2 angles. Ω purlins sit between trusses on two L40x40x1.5 clips. Truss spacing is at most 1.2 m. Loads are TS 498 snow (1.54 kN/m²) and EN 1991-1-4 uplift.

Primary text used: AISI S240-15, Chapter E "Trusses" plus its Commentary. The full PDF text was extracted locally from the AISI-hosted copy at https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf, which redirects to https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212323/AISI-S240-15.pdf. S240-15 consolidated the old S214 truss standard into Chapter E. I could not get the S240-20 text, so section numbers below are S240-15. Re-check them against -20, where the truss chapter may have been renumbered.

## 1. AISI S240 truss provisions: design, connections, bracing, heel bearing, uplift

### Takeaway
S240 Chapter E sets fixed analysis assumptions. Chords are continuous, but pinned at the heel, pitch breaks and splices. Webs are pinned at both ends. It also sets these rules:
- at least 4 screws per web-to-chord joint where the web lap is 75% of chord depth or more;
- a gusset-plate formula, valid only for plates 1.438–2.583 mm thick;
- strength reduction factors for coped (notched) heel chords, with a bearing-stiffener threshold of I_min ≥ 67,000 mm⁴;
- manufacturing and installation tolerances.

Permanent bracing is the building designer's responsibility. The Commentary suggests bottom-chord permanent restraint at no more than 10 ft (3.05 m).

### Cited Findings
- **Responsibilities**: these follow AISI S202 Section I1 (S240-15 §E2). Loading (§E3) is "Reserved", so loads come from the building code — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Materials**: sheet steel must be ASTM A1003 Type H, or A653 SS/HSLAS/HSLAS-F (§E4.1) — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Analysis model (§E4.3)**: chords are continuous except at the heel, pitch breaks and chord splices, which are modelled as pins. Webs are pinned at each end. A specific joint stiffness may be used only if the connection is designed for the forces that result from it — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Compression chord, C-shape (§E4.4.2.1)**:
  - Lx = distance between panel points, with Cm = 0.85.
  - Kx = 0.75 where the chord is continuous over at least one intermediate panel point and sheathing is attached directly. Otherwise Kx = 1.
  - Where purlins are attached, Ly = purlin spacing with Ky = 1. Where sheathing is attached, Ly = spacing of sheathing connectors.
  - Lt and Kt follow similar rules.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Compression chord, hat shape (§E4.4.2.1b)**: rules are similar, and for bending KL_t = purlin spacing — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Bending of chords (§E4.4.2.2)**:
  - With sheathing on the compression flange, Mn = Se·Fy.
  - With purlins on the compression flange, use lateral-torsional buckling (LTB) with KL = purlin spacing.
  - With sheathing or purlins on the tension flange only and the compression flange unbraced, use LTB. Near a panel point, the unbraced length runs from the panel point to the point of contraflexure.
  - This matters for uplift, when the top chord flange that is not braced by purlins is in compression.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **C-chord with a concentrated load at a panel point (§E4.4.2.3)**: check the combined interaction P/Pno + M/Mnxo + R/Rn ≤ 1.49/Ω, with Ω = 1.95 (ASD), or φ = 0.85 (LRFD). Rn is interior one-flange web crippling — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Tension chord (§E4.4.3)**: check axial plus bending (S100 C5.1). The axial force may be taken through the centroid — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Compression webs (§E4.4.4)**:
  - A special interaction equation (Eq. E4.4.4-1 with the factor R) applies only to C-webs attached back-to-back with the chord web, as in TrusSteel/Ultra-Span style. That arrangement is eccentric out of plane.
  - Concentrically loaded webs use the axial force through the centroid (§E4.4.4.2).
  - Effective lengths are measured between the centres of the end connection patterns.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Joint eccentricity (§E4.4.6)**: use a multiple-node analysis, or a single-node analysis that accounts for eccentricity. Then:
  - (a) If the web lap length is at least 75% of chord depth, check the chord for combined bending and shear (S100 Eq. C3.3.1-2). For screwed C-section trusses, **at least four screws per web-to-chord connection, uniformly distributed in the lapped area**.
  - (b) If the lap is less than 75% of chord depth, use the more severe Eq. C3.3.1-1.
  - (c) Check chord shear at mid-point between intersecting webs, with "a" = the smaller of the distance between fastener groups or the web centre-to-centre distance.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Why 75% matters (Commentary)**: the 75% lap is assumed to act as a web shear stiffener for the chord. The 4-screw minimum is "based on experience" — [AISI S240-15 Commentary](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Gusset plate compression (§E4.5.1)**:
  - Pn = Rg·b·t·Fy, with Rg = 0.47·(Wmin/Leff) + 0.3 ≤ 1.5 (Rg = 1.0 when Wmin/Leff > 1.5). Ω = 2.50 (ASD), φ = 0.60 (LRFD).
  - Wmin = the lesser of the plate width and the Whitmore section, using a 30° spread from the first fastener row.
  - Leff = average length between the last fastener rows of adjacent members.
  - Validity range (Table E4.5-1): design thickness 1.438–2.583 mm; Fy 228–345 MPa; Wmin/Leff 0.8–6.0; at least 2 rows × 2 fasteners from chord to plate.
  - Tension follows S100 C2 (§E4.5.2).
  - Commentary: edge stiffeners on both parallel edges gave about 25% more strength.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Fastening (§E4.6.1)**: the truss designer specifies the fastening system. Screws, bolts and welds are designed to S100. Other fasteners (clinch, rivet, etc.) need testing per S100 F1 or AISI S905 — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Coped C-sections at heel and pitch break (§E4.6.2)**:
  - Coping is permitted.
  - At a coped heel with a bearing stiffener of I_min ≥ 0.161 in⁴ (67,000 mm⁴): shear capacity × R = 0.976 − 0.532(dc/h) − 0.556(c/h) ≤ 1.0.
  - With a weaker stiffener, **web crippling governs**: end one-flange web crippling × R = 1.036 − 0.0505(dc/h) − 0.668(c/h) ≤ 1.0.
  - Limits: h/t ≤ 200, 0.10 < c/h < 1.0, 0.10 < dc/h < 0.4. Here c = cope length and dc = cope depth.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Commentary on copes**: coped members at pitch breaks may be reinforced against chord web buckling, for example with a same-thickness track that boxes the chord. Coping reduces both shear buckling and web crippling of the coped bottom chord at the heel (Koka, 1997) — [AISI S240-15 Commentary](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Serviceability (§E4.7)**: deflection may be computed with the full cross-section area — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Fabrication (§E5.3)**: maximum gap between web members is 12.7 mm unless the truss designer accepts more. Manufacturing tolerances (Table E5.5-1):
  - length ±12.7 mm up to 9.14 m, ±19.1 mm above;
  - height ±6.4 mm up to 1.52 m, ±12.7 mm above.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Installation (§E6.1)**:
  - Bow ≤ min(L/200, 50.8 mm).
  - Out of plumb ≤ min(depth/50, 50.8 mm).
  - For top-chord-bearing trusses, the design must specify the maximum gap from the inside of the bearing to the first web.
  - Source: [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Commentary on bracing**: "A maximum bottom chord permanent lateral restraint and brace spacing of 10 feet is suggested". The installer is responsible for erection and bracing — [AISI S240-15 Commentary](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Testing**: test connections that cannot be calculated per AISI S905. Whole trusses fall under S240 Appendix 2 (§E7) — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Truss design drawings**: one jurisdiction (Massachusetts 780 CMR) requires them to show permanent individual-member restraint and bracing per S214 §B6(a)/(c) — [780 CMR 2210.3](https://regulations.justia.com/states/massachusetts/780-cmr/chapter-22/section-2210/subsection-2210-3)

### Inferences and program actions
- **Minimum screws (HIGH)**: enforce at least 4 screws per web-to-chord joint in total, uniformly spread, regardless of the computed force. The program's "screws through both faces" should count the total. Also check that the swaged web end overlaps at least 0.75 × chord depth, i.e. at least 75 mm on a C100. Otherwise the stricter S100 C3.3.1-1 chord check applies.
- **Notched lips at heels (HIGH)**: notching chord lips at nodes is coping. At the heel, the program should either:
  - add a bearing stiffener with I_min ≥ 67,000 mm⁴ (for example a C100 vertical web placed directly over the bearing), or
  - reduce end web crippling with Eq. E4.6.2-2.
  
  Keep the cope inside the validity limits (dc/h < 0.4).
- **Gusset thickness (MEDIUM)**: the 1.5 mm gusset sits at the bottom edge of the validity range, since its design thickness after coating is about 1.44 mm against the 1.438 mm minimum. A plate thinner than 1.438 mm is outside the formula. The program should check gusset compression with the Whitmore width rather than only counting screws. Note that S240 requires at least 2×2 fasteners from chord to gusset.
- **Chord buckling lengths (HIGH)**: compute Ly = purlin spacing and Lx = panel spacing, using Kx = 0.75 only if the chord is continuous over a panel point. Under EN 1991-1-4 uplift the top chord flange that is not braced by purlins goes into compression. LTB then uses the panel-to-contraflexure length, or fly braces are needed.
- **Bottom-chord ceiling battens (HIGH)**: use them as restraint at ≤ 3.05 m (≤ 10 ft), and preferably at panel points. They must be screwed, not clipped (see Q5).
- **Inline web eccentricity (LOW)**: inline webs nest inside the chord, so they are concentric in plane. The back-to-back eccentric interaction (E4.4.4.1) does not apply. Joint eccentricity (node offset) still has to be modelled.

### Gaps
- I could not get the S240-20 text. Changes since -15 (renumbering, any revised heel provisions) are unverified.
- S202 §I1 (responsibilities) was not read.
- S240 itself gives no explicit truss-to-bearing uplift connection rule beyond "design per S100". Uplift tie-down comes from the building code and connector listings.

## 2. Inline truss practice (FRAMECAD, Howick, Scottsdale, SFS) and proprietary systems (Ultra-Span, TrusSteel, Aegis)

### Takeaway
FRAMECAD's public detail library shows these graded joint rules:
- standard joints;
- "F3/F4" joints that need extra screws on both sides;
- joints above F4 that need a screw connector plate on both faces.

It also gives 10g screws for girder connections and a "web positioning over supports" detail. That broadly matches the program's ">6 screws → gusset on both faces" rule. I found no public screw-count tables for Howick, Scottsdale or SFS, or for the swage/dimple/bolt variants.

### Cited Findings
- **FRAMECAD detail library**: lists R1–R13. R3 truss joints with extra screws, R4 reinforced joint (plate), R5 chord-to-chord reinforced connection, R6 reinforcing truss chords, R7 web positioning over supports, R8 truss-to-wall with triple grip, R9 truss-to-wall uplift with twist strap, R10 girder-to-wall, R11/R12 truss-to-girder (R12 with Multifix bracket), R13 saddle truss. Every sheet says "Always consult an engineer" — [FRAMECAD Roof framing details](https://knowledgehub.framecad.com/roof-framing-details)
- **FC-R3** (text extracted from the PDF): "Where F3 and F4 are indicated, use the detail … on both sides of the truss". "A screw connector plate is required where values greater than F4 are indicated". Use the plate detail on both sides when F5 and F6 are indicated. Pay special attention to minimum screw spacing and edge distance — [FC-R3 PDF](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Roof%20details%20files/fc-r3-roof-framing-details---framecad-roof-framing---truss-joint-connections-with-extra-screw-requirements.pdf?hsLang=en)
- **FC-R5**: a reinforcing plate on each side of the truss, fixed with 10g screws into each chord and each web — [FC-R5 PDF](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Roof%20details%20files/fc-r5-roof-framing-details---framecad-roof-framing---chord-to-chord-reinforced-connection.pdf?hsLang=en) (per search snippet)
- **FC-R6**: a chord reinforcing member fixed with 10g screws, at least one 10g screw into each web, with screw spacing set by the engineer. Under 300 mm is recommended — [FC-R6 PDF](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Roof%20details%20files/fc-r6-roof-framing-details---framecad-roof-framing---reinforcing-truss-chords.pdf?hsLang=en) (per search snippet)
- **FC-R11, truss to girder** (text extracted): the carried truss connects to the girder truss's **vertical web** with 10g screws. The note says "Consult with Engineer for each connection" — [FC-R11 PDF](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Roof%20details%20files/fc-r11-roof-framing-details---framecad-roof-framing---truss-to-girder-truss-connection-updated.pdf?hsLang=en)
- **Back-to-back C-webs (TrusSteel/Ultra-Span style)**: S240 has a special out-of-plane eccentric interaction equation for C-webs fastened back-to-back to the chord web (E4.4.4.1). That reflects how this connection type differs from inline (nested) webs — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Self-drilling screws**: the Commentary calls them the industry's common fastener, but clinches, rivets and similar are allowed if tested — [AISI S240-15 Commentary](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **TrusSteel temporary bracing trigger**: a stricter procedure applies where span > 60 ft (18.3 m) or truss spacing > 48 in o.c. (1.22 m) — [TrusSteel TB-98 (search snippet)](https://trussteel.com/wp-content/uploads/technical_bulletins/TB-98_07_17-Handling-Bracing-Sept-18-2017.pdf)

### Inferences and program actions
- **Screw-count grading (MEDIUM)**: the program's ">6 screws per face → gusset" rule mirrors FRAMECAD's escalation from "extra screws" to "connector plate on both sides". Two improvements:
  - (a) Check screw spacing and edge distance at least to S100 limits (3d spacing, 1.5d edge). With a 50 mm flange and 10g/12g screws, only about 2 columns × 3 rows fit on a swaged web end. So 6 per face is roughly a geometric limit and acceptable.
  - (b) Grade the gusset size by force, not only by count.
- **Girder connection (MEDIUM)**: FRAMECAD connects carried trusses to a **vertical web** of the girder, not to the chord alone. The program's L70x70x2 hanger angles should land on a girder vertical web or a vertical stiffener at each jack bearing point. If they do not, the girder chord sees a concentrated load and needs the E4.4.2.3 web-crippling interaction check.
- **Spacing at the bracing threshold (LOW)**: 1.2 m is right at the 48 in (1.22 m) TrusSteel threshold. Do not exceed it.

### Gaps
- No public Howick, Scottsdale or Steel Frame Solutions screw-pattern, dimple, swage-dimension or bolt data turned up in searches (patents only).
- MiTek Ultra-Span and Aegis connection details (back-to-back chords, clips) were not retrieved.
- The FRAMECAD R8 (triple grip), R10 and R12 PDFs were not read.

## 3. Truss-to-wall uplift and continuous load path

### Takeaway
Standard practice is a dedicated uplift connector at every truss-to-top-plate joint: a twist strap or triple grip (FRAMECAD), or Simpson CFS-listed ties (LTS, SP/SPH stud-plate ties) evaluated under ICC-ES AC261. The load path continues stud-to-plate down to the hold-downs. I could not retrieve numeric capacities.

### Cited Findings
- **FC-R9** (text extracted): a twist strap is connected "to stud with 12g screws" and "to top plate with 12g screws", with "Consult with Engineer" — [FC-R9 PDF](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Roof%20details%20files/fc-r9-roof-framing-details---framecad-roof-framing---truss-to-wall-uplift-connection-with-twist-strap-1.pdf?hsLang=en)
- **Separate connection types**: FRAMECAD has R8 (triple grip for ordinary trusses) and R10 (girder-to-wall), so girder bearings get their own detail — [FRAMECAD Roof framing details](https://knowledgehub.framecad.com/roof-framing-details)
- **Simpson LTS**: a CFS-category tension strap between two members, resisting light-to-medium uplift at the rafter or truss heel — [Simpson LTS](https://www.strongtie.com/rooftrussandrafterconnectorstiesandstraps_coldformedsteelconstruction/lts_strap/p/lts) (the page did not render for load values)
- **Simpson SP4/6/8 and SPH**: designed as CFS stud-to-plate uplift connections that continue the load path below the truss tie — [Simpson SP](https://www.strongtie.com/rooftrussandrafterconnectorstiesandstraps_coldformedsteelconstruction/sp_tie/p/sp); [SPH](https://strongtie.com/rooftrussandrafterconnectorstiesandstraps_coldformedsteelconstruction/sph_tie/p/sph)
- **Evaluation basis**: Simpson CFS connectors are evaluated under ICC-ES AC261 (connectors used with cold-formed steel) — [FL13872 evaluation](https://www.floridabuilding.org/upload/PR_Tech_Docs/FL13872_R5_AE_er_0124.pdf)
- **Stability depends on installation**: CFS trusses only perform as designed when installed vertical, in-plane, at the specified spacing and properly braced — [AISI S240-15 Commentary §E1.1](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)

### Inferences and program actions
- **Uplift check on the angle (HIGH)**: the program's L60x60x1.5 with screws behaves like a triple grip. Its screws work in shear for uplift, which is good. The program should still:
  - compute the net uplift reaction per truss (EN 1991-1-4 suction minus 0.9 × dead load, a light roof gives little counterweight);
  - check the screws in shear and bearing (S100 J4), and angle leg bending or prying;
  - require the angle on **both** faces, or a twist strap, at girder bearings, which carry several trusses' uplift.
- **Wall-side load path (MEDIUM)**: the program should report the uplift reaction to the wall module, so stud-to-track and anchors or hold-downs are designed for it.

### Gaps
- No numeric capacities for Simpson CFS ties (LTS, S/H1A, SPH) or FRAMECAD triple grip. Pages did not render. The Simpson C-CFS catalog would need a manual check.

## 4. Girder trusses: multi-ply, hangers, hip set

### Takeaway
Public details confirm two things: girder trusses get their own wall bearing detail (FC-R10), and carried trusses connect to girder vertical webs with 10g screws, or with a Multifix bracket (FC-R11/R12). S240 adds a combined axial + bending + web-crippling check wherever a C-chord takes a concentrated load at a panel point. Multi-ply fixing must be repeated on every ply.

### Cited Findings
- **Girder connection details**: FC-R10 girder-to-wall; FC-R11 truss-to-girder with 10g screws into the girder vertical web; FC-R12 with a Multifix bracket; FC-R13 saddle truss to truss — [FRAMECAD Roof framing details](https://knowledgehub.framecad.com/roof-framing-details); [FC-R11 PDF](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Roof%20details%20files/fc-r11-roof-framing-details---framecad-roof-framing---truss-to-girder-truss-connection-updated.pdf?hsLang=en)
- **Concentrated load at a panel point**: P/Pno + M/Mnxo + R/Rn ≤ 1.49/Ω (Ω = 1.95), where Rn is interior one-flange web crippling (§E4.4.2.3) — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Multi-ply batten fixing (MiTek, timber context)**: "With multi-ply trusses the fixing must be repeated on each ply", not applied to one ply only or into gaps between plies — [MiTek GANG-NAIL Guideline No.78](https://www.mitek.com.au/wp-content/uploads/2021/05/GN-Guideline-78.pdf)

### Inferences and program actions
- **Double girder ply connection (HIGH)**: the program should:
  - specify ply-to-ply screws or bolts along both chords and at each web, sized so the carried load is shared by both plies. The load enters one face only;
  - place a vertical web (or stiffener) of the girder at every jack and hip hanger location;
  - check the bottom chord with E4.4.2.3, or as a tension chord with local web crippling.
- **Hanger angles on the ply (MEDIUM)**: the L70x70x2 hangers should fasten through both girder plies, or into the near-side ply's vertical web, with the ply connection designed for the transfer.
- **Hip set layout (LOW)**: I found no source-backed hip-set layout rule (girder setback = half span, etc.). Keep the current geometry.

### Gaps
- No Simpson CFS hanger capacities and no public multi-ply screw schedule for CFS girders.
- No CFS hip-set layout guidance from FRAMECAD, Howick or MiTek was retrieved.

## 5. Purlin/batten to truss connections, roof plane bracing, top chord restraint

### Takeaway
Top-hat battens/purlins only act as top-chord restraint when they are screwed directly to the truss through both bottom flanges, with flat or hex-head fasteners. A fastener through the crest can tear out under lateral load. The restraint forces (about 2% of the chord force) still have to be taken by diagonal bracing in the plane or by a diaphragm. Uplift capacity of the batten-to-truss screws is often critical.

### Cited Findings
- **MiTek GN-78, minimum for battens to give chord restraint**:
  - (a) the batten is fixed directly to the truss through both flanges at the base, because fasteners through the top of the cap can tear the batten under lateral shear;
  - (b) flat-head nails or hex-head screws;
  - (c) the fastener head holds the flange firmly, neither loose nor over-driven;
  - (d) on multi-ply trusses, fix every ply;
  - (e) splice battens with fixings through both overlapping members onto the truss;
  - (f) clipped-on furring channels for ceilings do **not** restrain the chord, so supplementary bracing is needed.
  - Photos show truss chord buckling failures caused by poor fixing.
  - Source: [MiTek Guideline No.78](https://www.mitek.com.au/wp-content/uploads/2021/05/GN-Guideline-78.pdf)
- **Stratco**: fix the steel batten to every truss with a 10×16 mm hex-head self-drilling screw through **each flange**. Maximum batten spacing on tile roofs is 1200 mm — [Stratco steel framing roof batten](https://www.stratco.com.au/siteassets/pdfs/steel_framing_roof_batten.pdf) (via search snippet; the PDF returned 403)
- **Tested batten uplift (WA Government)**: 2 × M5.5 40 mm Batten Zip screws through a 40 mm deep, 0.55 mm BMT top-hat = **3.5 kN**. 75 mm smooth-shank nails are inappropriate for such battens in general and edge zones. The batten-to-rafter connection is "a critical connection in preventing roof failure" — [WA Building and Energy, tie-down guidance](https://wa.gov.au/media/65582/download) (via search snippet)
- **Top-hat spacing** is governed by member, fastener or sheeting capacity, with closer spacing at edge and end zones — [Stramit Top Hats Capacity Tables](https://www.stramit.com.au/assets/Technical-Resource-Documents/6fec0f3837/Top-Hats-Battens-Capacity-Tables-Product-Technical-Manual.pdf) (via search snippet)
- **Restraint design (TrusSteel)**:
  - Design restraint for at least 2% of the full member axial force.
  - Sheathing on the top chord is the most efficient restraint.
  - Lateral restraints accumulate force and must be transferred by diagonal (X) bracing in the chord plane, working as a flat truss to walls or drag struts, or by a diaphragm.
  - Z/furring members used as restraint must be designed for sheathing bending plus restraint axial load.
  - The building designer is responsible for permanent restraint.
  - Source: [TrusSteel Restraint Overview](https://trussteel.com/?p=581)
- **Effective lengths**: S240 lets the top chord use Ly = purlin spacing and, for hats, KLt = purlin spacing. This only holds if the purlins are restrained (§E4.4.2.1) — [AISI S240-15](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)

### Inferences and program actions
- **Purlin fixing (HIGH)**: the program's Ω purlins "between trusses with two L40x40x1.5 clips" are unusual. Normal practice is to run the hat **over** the top chords and screw through both hat flanges into the chord flange, using at least one hex-head 10g/12g screw per flange per truss.
  - If the purlin really sits between trusses (flush), the L40 clips must carry uplift (screw pull-out and clip prying) and the 2% restraint force.
  - In that case, also check whether the top chord still counts as laterally restrained.
  - Recommendation: either change to over-chord purlins, or calculate the clip uplift and restraint capacity explicitly.
- **Roof-plane X-bracing (HIGH)**: add diagonal steel straps in the roof plane (e.g. 30–40 × 1.0–1.2 mm, tensioned) in at least the end bays or every n bays. Unless sandwich panel or sheet diaphragm action is designed, purlins alone do not stabilise the truss set. The strap bay count and strap force (≥ 2% × Σ chord forces) can be computed.
- **Edge-zone spacing (MEDIUM)**: tighten purlin spacing and screw counts in EN 1991-1-4 edge and corner zones (F, G). Report screw uplift per purlin-truss crossing, compared against the screw pull-out and pull-over capacity in the 1.0–1.5 mm chord flange.

### Gaps
- No NASH Standard Part 2 batten or bracing table values retrieved (documents are paywalled).
- No SCI light steel roof guide values retrieved.
- No source on Turkish metal tile or sandwich panel manufacturer purlin spacing.

## 6. Ceiling (bottom chord) bracing and binders

### Takeaway
S240 Commentary suggests bottom-chord permanent restraint at no more than 10 ft (3.05 m). Restraint is recommended even when the bottom chord is in tension. Restraint is required when uplift puts the bottom chord in compression. Clipped furring channels do not count as restraint.

### Cited Findings
- **Spacing**: "A maximum bottom chord permanent lateral restraint and brace spacing of 10 feet is suggested", based on field experience and limited testing — [AISI S240-15 Commentary §E6](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Why it matters even in tension**: without restraint, compression webs push the bottom chord sideways, and the effective K of the compression web "could be considered to be as much as 2". Restraint is also required where wind uplift reverses the bottom chord into compression. A rule of thumb is to restrain chords at every panel point — [TrusSteel Restraint Overview](https://trussteel.com/?p=581)
- **Clipped furring channels**: they do not restrain the chord, so supplementary bottom-chord bracing is needed (AS 4440 §4.4.3 cited for timber) — [MiTek Guideline No.78](https://www.mitek.com.au/wp-content/uploads/2021/05/GN-Guideline-78.pdf)
- **Three restraint planes**: permanent stability bracing is needed in top chord, bottom chord and web planes. Forces collect in continuous lateral restraints and go to bearings or diaphragms through diagonal braces — [Permanent Stability Bracing of CFS Trusses (core.ac.uk record)](https://core.ac.uk/works/67218763) (abstract via search; full text returned 403)

### Inferences and program actions
- **Ceiling battens (HIGH)**: the program's ceiling battens "between bottom chords" must be screwed directly to the chords, at ≤ 3.05 m spacing (preferably ≤ panel spacing). They also need diagonal bracing or a designed ceiling diaphragm (gypsum board) to anchor them. Under EN wind uplift, compute bottom-chord compression with Ly = batten spacing.
- **Long compression webs (MEDIUM)**: add web continuous lateral restraint (CLR) with diagonals for long compression webs. In single-storey Pratt trusses with span ≤ 10–12 m, the web nearest the apex can exceed about 1.8–2 m. Check it with L = full length, and add a mid-length CLR line if it fails.

### Gaps
- No CFSBCSI B3 numeric tables (diagonal spacing, maximum trusses between diagonals) were retrieved. The booklet is only on Scribd and SBCA.

## 7. Common failure modes of CFS trusses

### Takeaway
Reported failure modes:
- compression chord buckling (lateral-torsional, out-of-plane, inward torsional), often driven by restraint spacing and poor batten fixing;
- web crippling and shear at coped heels;
- connection and chord local failure at joints;
- instability during erection without temporary bracing.

Design equations can be conservative for chords but predict the wrong failure mode in a significant share of tests.

### Cited Findings
- **Waikato thesis (2024)**: 8 full-scale tests on lipped C-section chord Howe trusses, varying lateral restraint spacing:
  - Failures were lateral-torsional, out-of-plane and inward torsional buckling.
  - Design standards predicted the wrong failure mode in 37.5% of cases.
  - Predicted/experimental capacity ratios were as low as 0.7 (wider restraints) and 0.5 (close restraints). The equations were conservative.
  - Source: [Rokocakau 2024, Univ. of Waikato](https://researchcommons.waikato.ac.nz/entities/publication/a903b943-cccc-4f77-a2f7-d8a447be965f) (via search snippet)
- **Heel copes**: coping reduces shear buckling and web crippling strength of the bottom chord. Without an adequate bearing stiffener, web crippling governs the heel (Koka 1997, UMR) — [AISI S240-15 Commentary §E4.6.2](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Pitch-break copes**: unreinforced copes at pitch breaks can cause chord web buckling. Boxing with a track is the suggested fix — [AISI S240-15 Commentary](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **Poor batten fixing**: photographed cases where poor batten fixing led to dramatic chord buckling failures — [MiTek Guideline No.78](https://www.mitek.com.au/wp-content/uploads/2021/05/GN-Guideline-78.pdf)
- **Batten screw pull-through**: a known roof failure mode under wind uplift, from small- and full-scale tests (Sivapathasundaram & Mahendran) — [BL record](https://eld.bl.uk/catalog/100031329124_0x000001) (via search snippet)
- **Installation-dependent performance**: performance depends on vertical, in-plane installation and bracing. The plumb and bow tolerances exist for this reason — [AISI S240-15 §E6 and Commentary](https://www.buildusingsteel.org/wp-content/uploads/2023/06/AISI-S240-15.pdf)
- **System reliability**: research (SSRC 2017) studies how CFS roof truss systems with restraint redistribute load — [AISC/SSRC 2017](https://www.aisc.org/globalassets/continuing-education/ssrc-proceedings/2017/experimental-study-on-system-reliability-of-cold-formed-steel-roof-trusses.pdf) (not read in detail)

### Inferences and program actions
- **Heel check (HIGH)**: add an explicit heel check covering coped chord web crippling or shear with the R factors, a bearing stiffener or vertical web over the support, and the screw group of the heel joint. The 250 mm heel with notched lips is exactly the configuration S240 singles out.
- **Uplift chord buckling (HIGH)**: add a top-chord LTB check under uplift, where the flange that is not braced by purlins is in compression.
- **Erection note (MEDIUM)**: add a temporary bracing note to the drawing output, for example "CFSBCSI B2: lateral restraints + diagonals before roof cladding, max bow L/200, plumb d/50".

### Gaps
- No documented CFS truss collapse case studies (forensic reports) were found within the tool budget.
- No connection-test papers giving screwed inline joint capacities (e.g. swaged web-to-chord tests) were retrieved.
