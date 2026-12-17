;;; nw-mesh2solid.lsp
;;; 把檢視器「匯出 DXF」產生的 Polyface 網格轉成 AutoCAD 3D 實體（3D Solid）。
;;;
;;; 用法（AutoCAD 2010 以上，需完整版 AutoCAD，LT 沒有 AutoLISP／實體功能）：
;;;   1. 開啟匯出的 .dxf（建議先另存成 .dwg）。
;;;   2. 指令 APPLOAD 載入本檔（或把檔案拖進繪圖區）。
;;;   3. 執行 NWSOLID。
;;;
;;; 做法：匯出檔每個物件是一個圖塊（名稱 NW<編號>_<名稱>），圖塊裡每個連通的部件是一個 Polyface。
;;; 對每個 Polyface：複製到模型空間 → MESHSMOOTH（不平滑化）轉成網格物件 → CONVTOSOLID 轉成實體
;;; → 成功就把實體放回圖塊、刪掉原本的 Polyface；不封閉（有破洞）的網格轉不成實體，保留原本的 Polyface。
;;; 圖塊屬性、圖層都不變。整個過程是一個復原步驟（U 可一次還原）。
;;; 訊息用英文，避免 AutoCAD 以 Big5 讀 UTF-8 檔時出現亂碼。
;;; 完成後列出轉換成功／失敗的數量，失敗的圖塊名稱存在變數 *NW-FAILED*（可用 !*NW-FAILED* 查看）。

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

;; 一個 Polyface（已在模型空間）→ 3D 實體的圖元名稱；失敗傳回 nil，並刪掉中間產物
(defun nw:to-solid (en / last1 mesh sol)
  (setq last1 (entlast))
  (vl-catch-all-apply 'command-s (list "_.MESHSMOOTH" en ""))
  (setq mesh (entlast))
  (if (or (eq mesh last1) (/= (cdr (assoc 0 (entget mesh))) "MESH"))
    (progn (if (entget en) (entdel en)) nil)
    (progn
      (setq last1 (entlast))
      (vl-catch-all-apply 'command-s (list "_.CONVTOSOLID" mesh ""))
      (setq sol (entlast))
      (if (and (not (eq sol last1)) (= (cdr (assoc 0 (entget sol))) "3DSOLID"))
        sol
        (progn
          (if (entget mesh) (entdel mesh))
          (if (and sol (entget sol) (not (eq sol last1))) (entdel sol))
          nil
        )
      )
    )
  )
)

(defun c:NWSOLID (/ doc blks ms oldvars nOk nFail nBlk name tmp sol solObj failed)
  (setq doc  (vla-get-ActiveDocument (vlax-get-acad-object))
        blks (vla-get-Blocks doc)
        ms   (vla-get-ModelSpace doc)
        nOk 0 nFail 0 nBlk 0 failed nil)
  (setq oldvars (mapcar '(lambda (v) (cons v (getvar v)))
                        '("CMDECHO" "SMOOTHMESHCONVERT" "FACETERSMOOTHLEV" "DELOBJ")))
  (setvar "CMDECHO" 0)
  (setvar "SMOOTHMESHCONVERT" 2)   ; 轉成平面（不平滑），共面的小面合併
  (setvar "FACETERSMOOTHLEV" 0)    ; MESHSMOOTH 不做平滑
  (setvar "DELOBJ" 1)              ; 轉換後刪掉來源物件
  (vla-StartUndoMark doc)
  (vlax-for blk blks
    (setq name (vla-get-Name blk))
    (if (and (= (vla-get-IsLayout blk) :vlax-false)
             (= (vla-get-IsXRef blk) :vlax-false)
             (wcmatch (strcase name) "NW#*"))
      (progn
        (setq nBlk (1+ nBlk))
        (if (= 0 (rem nBlk 50)) (princ (strcat "\rBlocks processed: " (itoa nBlk))))
        (foreach o (nw:obj-list blk)
          (if (= (vla-get-ObjectName o) "AcDbPolyFaceMesh")
            (progn
              (setq tmp (nw:copy-to doc o ms))
              (setq sol (nw:to-solid (vlax-vla-object->ename tmp)))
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
  (vla-Regen doc acAllViewports)
  (setq *NW-FAILED* (reverse failed))
  (princ (strcat "\nNWSOLID done: " (itoa nBlk) " blocks, "
                 (itoa nOk) " parts converted to 3D solids, "
                 (itoa nFail) " open parts kept as meshes (block names: !*NW-FAILED*)."))
  (princ)
)

(princ "\nnw-mesh2solid.lsp loaded. Type NWSOLID to convert meshes to 3D solids.")
(princ)
