;;; nw-mesh2solid.lsp
;;; 把檢視器「匯出 DXF」產生的 Polyface 網格轉成 AutoCAD 3D 實體（3D Solid）。
;;;
;;; 用法（AutoCAD 2015 以上完整版；LT 沒有 AutoLISP／實體功能）：
;;;   1. 開啟匯出的 .dxf（建議先另存成 .dwg）。
;;;   2. 載入本檔：指令 APPLOAD 選本檔按「載入」，或把本檔拖進繪圖區，
;;;      或在指令列輸入 (load "C:/路徑/tools/nw-mesh2solid.lsp")（路徑用 / 分隔）。
;;;   3. 輸入 NWSOLID。完成時指令列會顯示 "NWSOLID done: …"（按 F2 看完整紀錄）。
;;;
;;; 做法：匯出檔每個物件是一個圖塊（名稱 NW<編號>_<名稱>），圖塊裡每個連通的部件是一個 Polyface。
;;; 對每個 Polyface：讀出頂點與面 → 用 entmake 在模型空間建立同樣的網格物件（MESH）→ CONVTOSOLID 轉成實體
;;; → 成功就把實體放回圖塊、刪掉原本的 Polyface；不封閉（有破洞）的網格轉不成實體，保留原本的 Polyface。
;;; 第一版用 MESHSMOOTH 把 Polyface 轉成網格，但 MESHSMOOTH 會跳出「非基本物件」確認對話框，在腳本裡被取消，
;;; 結果全部沒轉、指令列只剩 *Cancel*；現在改用 entmake 直接建 MESH，不經過 MESHSMOOTH。
;;; 圖塊屬性、圖層都不變。整個過程是一個復原步驟（U 可一次還原）。
;;; 訊息用英文，避免 AutoCAD 以 Big5 讀 UTF-8 檔時出現亂碼。
;;; 失敗的圖塊名稱存在變數 *NW-FAILED*（指令列輸入 !*NW-FAILED* 查看）。

(vl-load-com)

(defun nw:obj-list (blk / lst)
  (vlax-for o blk (setq lst (cons o lst)))
  (reverse lst)
)

(defun nw:copy-to (doc obj owner / arr res)
  (setq arr (vlax-make-safearray vlax-vbObject '(0 . 0)))
  (vlax-safearray-put-element arr 0 obj)
  (setq res (vla-CopyObjects doc arr owner))
  (vlax-safearray-get-element (vlax-variant-value res) 0)
)

;; Polyface 圖元 → (頂點清單 . 面清單)；面是 0 起算的頂點索引清單
(defun nw:read-pface (en / e d fl pts faces f)
  (setq e (entnext en))
  (while (and e (= (cdr (assoc 0 (setq d (entget e)))) "VERTEX"))
    (setq fl (cdr (assoc 70 d)))
    (cond
      ((= (logand fl 192) 192) (setq pts (cons (cdr (assoc 10 d)) pts)))
      ((= (logand fl 128) 128)
       (setq f nil)
       (foreach c '(71 72 73 74)
         (if (and (assoc c d) (/= 0 (cdr (assoc c d))))
           (setq f (cons (1- (abs (cdr (assoc c d)))) f))))
       (if (>= (length f) 3) (setq faces (cons (reverse f) faces))))
    )
    (setq e (entnext e))
  )
  (cons (reverse pts) (reverse faces))
)

;; 頂點＋面 → 模型空間的 MESH 圖元（entmake），失敗傳回 nil
(defun nw:make-mesh (pts faces layer / lst n)
  (setq n 0)
  (foreach f faces (setq n (+ n 1 (length f))))
  (setq lst (list (cons 92 (length pts)) '(91 . 0) '(72 . 0) '(71 . 2) '(100 . "AcDbSubDMesh")
                  (cons 8 layer) '(100 . "AcDbEntity") '(0 . "MESH")))
  (foreach p pts (setq lst (cons (cons 10 p) lst)))
  (setq lst (cons (cons 93 n) lst))
  (foreach f faces
    (setq lst (cons (cons 90 (length f)) lst))
    (foreach i f (setq lst (cons (cons 90 i) lst))))
  (setq lst (append (reverse lst) '((94 . 0) (95 . 0) (90 . 0))))
  (if (entmake lst) (entlast))
)

;; MESH → 3D 實體圖元；失敗傳回 nil，並刪掉中間產物
(defun nw:to-solid (mesh / last1 sol)
  (setq last1 (entlast))
  (vl-catch-all-apply 'command-s (list "_.CONVTOSOLID" mesh ""))
  (setq sol (entlast))
  (if (and sol (not (eq sol last1)) (= (cdr (assoc 0 (entget sol))) "3DSOLID"))
    sol
    (progn
      (if (entget mesh) (entdel mesh))
      (if (and sol (not (eq sol last1)) (entget sol)) (entdel sol))
      nil
    )
  )
)

(defun c:NWSOLID (/ doc blks oldvars olderr nOk nFail nBlk nPf name pf mesh sol solObj failed)
  (setq doc  (vla-get-ActiveDocument (vlax-get-acad-object))
        blks (vla-get-Blocks doc)
        nOk 0 nFail 0 nBlk 0 nPf 0 failed nil)
  (if (= (getvar "TILEMODE") 0) (setvar "TILEMODE" 1))   ; 暫存網格要建在模型空間
  (setq oldvars (mapcar '(lambda (v) (cons v (getvar v)))
                        '("CMDECHO" "SMOOTHMESHCONVERT" "DELOBJ")))
  (setq olderr *error*)
  (defun *error* (msg)
    (foreach v oldvars (setvar (car v) (cdr v)))
    (vla-EndUndoMark doc)
    (setq *error* olderr)
    (princ (strcat "\nNWSOLID stopped: " msg
                   " (converted so far: " (itoa nOk) ", failed: " (itoa nFail) ")"))
    (princ)
  )
  (setvar "CMDECHO" 0)
  (setvar "SMOOTHMESHCONVERT" 2)   ; 轉成平面（不平滑），共面的小面合併
  (setvar "DELOBJ" 1)              ; 轉換後刪掉來源網格
  (vla-StartUndoMark doc)
  (princ "\nNWSOLID: converting meshes in NW* blocks...")
  (vlax-for blk blks
    (setq name (vla-get-Name blk))
    (if (and (= (vla-get-IsLayout blk) :vlax-false)
             (= (vla-get-IsXRef blk) :vlax-false)
             (wcmatch (strcase name) "NW#*"))
      (progn
        (setq nBlk (1+ nBlk))
        (if (= 0 (rem nBlk 20)) (princ (strcat "\rBlocks processed: " (itoa nBlk) "   ")))
        (foreach o (nw:obj-list blk)
          (if (= (vla-get-ObjectName o) "AcDbPolyFaceMesh")
            (progn
              (setq nPf (1+ nPf))
              (setq pf (nw:read-pface (vlax-vla-object->ename o)))
              (setq mesh (if (and (car pf) (cdr pf)) (nw:make-mesh (car pf) (cdr pf) (vla-get-Layer o))))
              (setq sol (if mesh (nw:to-solid mesh)))
              (if sol
                (progn
                  (setq solObj (vlax-ename->vla-object sol))
                  (vla-put-Layer solObj (vla-get-Layer o))
                  (nw:copy-to doc solObj blk)
                  (vla-Delete solObj)
                  (vla-Delete o)
                  (setq nOk (1+ nOk))
                )
                (progn
                  (setq nFail (1+ nFail))
                  (if (not (member name failed)) (setq failed (cons name failed)))
                )
              )
            )
          )
        )
      )
    )
  )
  (vla-EndUndoMark doc)
  (foreach v oldvars (setvar (car v) (cdr v)))
  (setq *error* olderr)
  (vla-Regen doc acAllViewports)
  (setq *NW-FAILED* (reverse failed))
  (princ (strcat "\nNWSOLID done: " (itoa nBlk) " blocks, " (itoa nPf) " meshes, "
                 (itoa nOk) " converted to 3D solids, "
                 (itoa nFail) " open meshes kept (block names: !*NW-FAILED*)."))
  (if (= nBlk 0) (princ "\nNo NW* blocks found: open the DXF exported by the viewer (Export DXF)."))
  (princ)
)

(princ "\nnw-mesh2solid.lsp loaded. Type NWSOLID to convert meshes to 3D solids.")
(princ)
