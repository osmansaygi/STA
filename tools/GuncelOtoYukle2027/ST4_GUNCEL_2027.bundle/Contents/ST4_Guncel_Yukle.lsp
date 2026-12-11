;; ST4 GUNCEL 2027 otomatik yukleyici.
;; AutoCAD 2027 acilisinda NETLOAD\GUNCEL_2027 icindeki en son Plan ID ve Yardimci
;; DLL'ini (dosya adindaki tarih damgasina gore) oturum basina bir kez NETLOAD eder.
;; Elle NETLOAD gerekmez; yeni teslim bir sonraki acilista kendiliginden alinir.
(vl-load-com)

(setq st4g:klasor "C:\\Users\\BEYKENT\\Documents\\CURSOR\\Osman_donusum\\NETLOAD\\GUNCEL_2027")

(defun st4g:son (desen / l)
  (setq l (vl-directory-files st4g:klasor desen 1))
  (if l (strcat st4g:klasor "\\" (last (acad_strlsort l))))
)

;; Plan once, Yardimci sonra (Core Console testlerindeki sira). Yuklu derleme tekrar yuklenmez.
(defun st4g:yukle (/ p ad)
  (if (not (vl-bb-ref 'st4g:yuklendi))
    (progn
      (vl-bb-set 'st4g:yuklendi T)
      (foreach desen '("ST4_Plan_ID_Ciz_2027_*.dll" "ST4_Yardimci_2027_*.dll")
        (if (setq p (st4g:son desen))
          (progn
            (prompt (strcat "\nST4 GUNCEL yukleniyor: " (vl-filename-base p)))
            (command "_.NETLOAD" p)
          )
          (prompt (strcat "\nST4 GUNCEL: " desen " bulunamadi (" st4g:klasor ")."))
        )
      )
    )
  )
  (princ)
)

;; Komut cagrisi yalniz S::STARTUP icinde (lisp yuklenirken command kullanilmaz).
(cond
  ((null s::startup) (defun-q s::startup () (st4g:yukle)))
  ((= (type s::startup) 'LIST)
   (if (not (member '(st4g:yukle) s::startup))
     (setq s::startup (append s::startup '((st4g:yukle))))))
  (T
   (setq st4g:onceki-startup s::startup)
   (defun-q s::startup () (st4g:onceki-startup) (st4g:yukle)))
)
(princ)
