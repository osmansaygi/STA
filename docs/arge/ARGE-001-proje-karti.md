# ARGE-001 — Proje kartı ve Proje Paneli

- Durum: pilot (11.12.2026). Kaynak: Ar-Ge raporu 2026-12, "tek proje kartı" önerisi.
- Sorun: aynı proje bilgisi (yer, taraflar, deprem, zemin) her programda ayrı ayrı okunuyor / elle giriliyor; programlar arasında tutarsızlık kimse fark etmeden rapora giriyor.

## Kararlar (kullanıcıya önerildi, itiraz gelmedi)
1. Kart proje klasöründe durur: `PROJE.json`. Programlar açılan dosyanın klasöründe ve 3 üst klasörde arar.
2. Çok bloklu projede tek kart; bloğa özel değerler `bloklar` altında.
3. Panel ayrı masaüstü programıdır; AutoCAD gerektirmez.
4. Pilot: Kazı Raporu.
5. Kart yoksa program bugünkü gibi çalışır. (11.12 değişti) Kart kendiliğinden oluşur ve güncellenir: programlar okuma başında `ProjePaneli.exe --guncelle <dosya>` çağırır; mühendisin Paneli açması gerekmez.
6. Ortak bilgi kartta, programa özel girdi programın kendi kaydında kalır.
7. Kaynak önerisi dolu alanı ezmez; fark "çelişki" olarak gösterilir, kararı mühendis verir.
8. Hesaba giren zemin değerleri (c, φ, γ) başka programa yalnız kartta ONAYLIYSA ve programın kendi kaynağı değer vermediyse geçer.
9. Programlar karta yalnız `Oner` ile yazar (kaynak "program: <ad>"); karttaki değeri değiştirmez.

## Bir programı karta bağlama tarifi
1. csproj: `<Compile Include="..\Ortak\ProjeKarti\*.cs" Link="Ortak\ProjeKarti\%(Filename)%(Extension)" />`
2. Okuma sonunda `ProjeKarti.Bul(dosya)`; dolu alanları `Al("Kimlik.Il")` ile girdiye uygula; not düş.
3. Çıktı üretilince boş ortak alanları `Oner(anahtar, deger, Kaynaklar.Program("…"))` + `Kaydet()`.
4. Formda "Proje kartı: …" şeridi ve "Proje Paneli…" düğmesi. Örnek: `KaziRaporu/KartBaglantisi.cs`.

## Ölçüt (pilot sonunda bakılacak)
- Yeni projede Kazı Raporu formunda elle yazılan alan sayısı (hedef: yalnız kazıya özel olanlar).
- Panelin gerçek 3 projede eksiksiz doldurduğu zorunlu alan oranı.
