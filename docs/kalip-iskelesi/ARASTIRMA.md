# Kalıp iskelesi hesabı — araştırma (10.12.2026)

Kapsam: döşeme / kiriş / kolon-perde kalıbını taşıyan geçici sistem (cephe iş iskelesi değil). İki sistem: **A endüstriyel** (plywood + H20 + teleskopik dikme; kolonda H20 + 2UPN80 kuşak + DW15/Ø17 gergi + payanda), **B ahşap** (2,4 cm tahta/kontrplak + 5x10 kadron + 10x10 yastık + 10x10/yuvarlak ahşap dikme; kolonda kadron kuşak + gergi/kelepçe + payanda).

## Esas: ÇŞB Kalıp ve Kalıp İskelesi Tebliğ taslağı (2020)
Kaynak: https://sanalsantiye.com/wp-content/uploads/2020/01/Kal%C4%B1p-ve-Kal%C4%B1p-%C4%B0skelesi-Teblig-Tasla%C4%9F%C4%B1.pdf (Resmî Gazete'de yayımı doğrulanamadı → raporda "Tebliğ taslağı" denir). STASteel 3.4.16 kalıp iskelesi modülü (KOS, Derbent örnekleri) bu esasla uyumlu: GK=2, Q=2,5 kN/m², P_max=58,5 kPa.

- Yük: beton+donatı ≥ 25 kN/m³; hareketli ≥ 2,5 kN/m²; toplam ≥ 5 kN/m². G+Q katsayısız; malzeme karakteristik dayanımı / GK (=2; büyük açıklık/kat yüksekliği alanı ≥ %50 ise 3).
- Basit yöntem sınırı: döşeme ≤ 30 cm, kiriş kesiti ≤ 0,5 m², açıklık ≤ 6 m, kat yüksekliği ≤ 3,5 m; dışında TS EN 12812 sınıf B (γG 1,35 / γQ 1,5).
- Dikme yükü: N = 1,1·(G+Q)·A_etki.
- **500 m² üstü toplam inşaat alanlı binada ahşap taşıyıcı iskele kullanılamaz (madde 5(2)).**
- Yanal basınç: P_max = 8,5 + 950·R/(T+18) kPa, hidrostatik 25·h ile sınırlı. (DIN 18218 F3: (14v+18)K1; ACI 347: 7,2+785R/(T+17,8) — seçenek.)
- Sürekli kiriş (≥3 açıklık, w çizgisel yük, F = f_k/2, E karakteristik):
  - eğilme L = 3,16·√(F_b·S/w) (M = wL²/10)
  - sehim L = 0,845·∛(E·I/w) (Δ = wL⁴/145EI ≤ L/240)
  - kesme L = F_v·A/(0,9w) (V = 0,6wL, τ = 1,5V/A)
  - mesnet tepkisi L = F_n/(1,1w) (dikme/gergi aralığı)
- Ahşap dikme (NDS): F_cE = 0,822E/(l_e/d)², α = F_cE/F_c*, F_c* = f_c/2, C_p = (1+α)/1,6 − √(((1+α)/1,6)² − α/0,8), N = C_p·F_c*·A. Ahşap dikme ≥ 10x10, eksiz; etkin boy çaprazlar arası.
- Levha (EN 636 F15/E15: f_m 15, E 1500 MPa — ihtiyatlı; üretici değeri girilebilir). Tahta C14: f_m 14, E 4700, f_v 3, ρ 290.
- Söküm (asgari): kolon/perde 1 gün, döşeme 7 gün, kiriş 14 gün.

## Endüstriyel üretici değerleri
- H20 (EN 13377, Doka H20 top): M_izin 5,0 kNm, Q_izin 11,0 kN, EI 450 kNm²; STASteel kesiti A 96,4 cm², I 4570 cm⁴, W 457 cm³ (tutarlı).
- Teleskopik dikme EN 1065 sınıf D 20 kN / E 30 kN (izin); Eurex 20: 300 boyda ≈ 21,7 kN. STASteel teleskopik CHS60x2,5 Nd 20 kN, masa tipi 40 kN.
- Gergi DW15: 90 kN izin. Tipik: levha altı H20 ≤ 0,50 m, taşıyıcı H20 ≤ 2,00 m.

## Belirsiz / kaynaklar arası farklar
- Yanal basınç yöntemleri %25'e kadar ayrışır (R=2, T=20: Tebliğ 58,5; ACI 48,7; DIN F3 46).
- Ahşap dikme: TS 647 ω yöntemi Tebliğ NDS'den ≈ %35 düşük (10x10, 3 m: 24 / 36,7 kN).
- Tebliğ Tablo 2 (taşıyıcı kiriş aralığı) yalın formülle birebir üretilemedi (ek azaltma olabilir).
- Tebliğ'de "birincil" = levhanın hemen altındaki kiriş; STASteel/Doka adlandırması farklı — programda tek ve açık adlandırma kullanılmalı.
