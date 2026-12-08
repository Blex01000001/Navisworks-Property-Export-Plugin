# TODO

狀態：第一版已完成程式碼，尚未在實機編譯／測試（開發環境無 Navisworks 與 Windows）。

## 待辦（需在公司電腦驗證）

1. ~~編譯~~ 已在公司電腦驗證通過。
2. 驗證 `build.bat install` 產生的 bundle 能在 Manage 2023 載入（先前 `%APPDATA%\Autodesk Navisworks Manage 2023\Plugins` 實測不會被載入）。
3. 確認按鈕在 Add-ins 頁籤的實際位置。
4. 驗證 `DoubleLength`／`DoubleAngle` 的 `ToDouble()` 單位（模型單位、弧度）。
5. 驗證 `ModelItem` 去重：同時選取父節點與子節點並勾「含子物件」，筆數是否重複。
6. `Plugin` 開發者 ID `NPEX` 是否與其他外掛衝突。
7. 用大量物件（數萬）測效能與取消功能。

## 已知限制

- 去重依賴 `HashSet<ModelItem>`；若 `ModelItem` 未覆寫 `Equals`，會重複匯出。
- 進度視窗使用 `DoEvents`，處理期間 Navisworks 主視窗仍會短暫無回應。
- 展開子物件階段沒有進度與取消。
- 摘要「出現次數」是屬性出現次數（同物件內重複的同名屬性會重複計）。
- 不匯出三角網格，只有外框。

## 建議改善方向

- 輸出「依 ClassDisplayName 分組」的摘要，更貼近之後的參數化重建。
- 增加屬性名稱過濾，或只匯出指定類別。
- 超大量時分檔輸出（例如每 1 萬物件一檔）。
- 增加 NDJSON 輸出，方便後續串流處理。

## 實機匯出觀察（133 個物件的樣本）

- `instanceGuid` 全部是全零，已從輸出移除；S3D 物件請用 `SP3D` 類別的 `SP3d Moniker` / `Object OID`。
- Smart 3D 屬性集中在「幾何群組」節點（類別內部名稱 `SP3D`）；管線／管段等上層節點只有「項目」「TimeLiner」。
- Navisworks 內建類別顯示名稱隨介面語言（例如「項目」），內部名稱（`LcOaNode`）穩定；S3D 屬性值多為帶單位字串（如 `1.92 kg`、`20in x 1in`）。
- bbox 座標為模型單位（公尺），與 S3D 的 Location（W/S/EL）一致，東向為正。

## 第二批實機觀察（3943 節點：結構、管線、設備、維修空間）

- 只有 1677 個節點有 `SP3D`；其餘多為「Geometry」葉節點（1704 個，只有名稱／材料／幾何旗標）。已加「只匯出有 SP3D 的節點」選項。
- 材料、幾何旗標、TimeLiner 約佔 JSON 體積一半，已加略過選項。
- SP3D 屬性依物件種類有 19 種 schema（支撐、閥門、型鋼、直管、管件、設備、Port、維修空間…）；設備沒有尺寸屬性，Port 沒有位置與方向。
- 屬性中沒有旋轉或端點資訊（參數化重建的主要缺口）。
- 待驗證：新篩選選項在實機的輸出（`itemCount` 現在放在 `items` 之後，`meta.scannedCount` 為掃描數）。
