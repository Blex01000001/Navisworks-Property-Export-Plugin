# Navisworks Property Export Plugin

[English](README.md) | **繁體中文**

Navisworks Manage／Simulate 2021～2023 外掛，加上一個單檔、離線的網頁檢視器，專為 Intergraph Smart 3D（SP3D）發佈的廠房模型（例如 LNG 廠）設計。

- **匯出**：從 Navisworks 匯出選取物件的所有屬性（可選擇一併匯出真實三角網格、顏色、模型樹與選集）。
- **檢視與調整**：在任何新版瀏覽器開啟 `viewer/index.html`，重建 3D 模型、查看屬性、調整管線、閥門與保溫，並匯出 AutoCAD 可用的 DXF。

全部在本機執行。外掛只讀取、不修改模型；外掛和檢視器都沒有任何網路連線程式碼，專案資料不會離開電腦。

> 完整使用手冊（安裝、疑難排解、檔案格式、檢視器每個選項）在 [docs/manual.zh-TW.md](docs/manual.zh-TW.md)。本頁是功能概覽。

## 可以做什麼

### 1. 從 Navisworks 匯出屬性

「增益集（Add-ins）」頁籤的「**匯出屬性**」按鈕，對目前選取或任一個選集／搜尋集輸出：

| 檔案 | 內容 |
|---|---|
| `名稱.properties.json` | 每個物件的所有屬性類別（顯示名稱＋內部名稱、原始型別的值）、模型路徑、外框、Navisworks 顏色與透明度、GUID、來源檔、模型樹與選集成員。 |
| `名稱.summary.csv` | 屬性結構摘要：每個類別／屬性的出現次數與最多 3 個範例值（Excel 可直接開啟）。 |
| `名稱.meshes.json`＋`名稱.meshes.bin` | （選用）透過 Navisworks COM API 取得的真實三角網格，同一物件內不同顏色的零件分段記錄（例如閥門手輪與閥體不同色）。 |

選項：

- 範圍：目前選取，或文件裡任一個選集／搜尋集；只匯出範圍內的物件，或包含所有子物件。
- 篩選：只匯出有 SP3D 屬性的節點；略過材料、幾何旗標、TimeLiner 類別。
- 同時匯出選集與搜尋集的成員（檢視器的集合清單目前先不顯示）。
- 安全：超過 5000 個物件先詢問、隨時可取消、取消或失敗不留下殘缺檔案、覆蓋前確認。

典型用途：了解 Smart 3D 模型裡實際有哪些屬性，並把資料提供給檢視器或其他工具。

### 2. 用離線網頁檢視器查看模型

用 Chrome 或 Edge 開啟 `viewer/index.html`（需要 WebGL2，不需安裝、不需網路），匯入檔案或把整個匯出資料夾拖進頁面。模型會先用外框與屬性在數秒內畫出，真實網格在背景載入。

**顯示**

- 有匯出網格時畫真實形狀；否則依外框與 SP3D 屬性擬合形狀：直管與斜管、彎頭、三通、異徑管、法蘭、閥門、型鋼、欄杆、樓梯、爬梯、管支撐與簡單的設備。
- 半透明保溫：檢視器辨識哪些三角形屬於保溫殼（依離管中心線的距離、連通區塊等方法），管子、閥體與法蘭保持實心，保溫不透明度可調。
- 依類別上色（直管、管件、閥門、控制閥、安全閥、儀表、設備、結構、管支撐…），每類可單獨開關；或切換成 Navisworks 原色。
- 上方分頁工具列（檔案／常用／顯示），左側欄整欄給選集樹。
- 和 Navisworks 一樣的選集樹（檔案 › 區域 › 管線號 › 管件）與來源檔篩選（比對名稱與屬性值的全文搜尋目前先不顯示）。
- 線框、圓周分段品質、近／遠截面、旋轉軸心設定，亮／暗主題（或跟隨系統）。

**操作與查詢**

- 旋轉、平移（滑鼠或 W/A/S/D）、可穿過平台的縮放、雙擊聚焦、自動置中（排除離群物件）。
- 點選物件查看解析後的屬性（管徑、長度、斷面、重量、位置）與所有原始屬性。
- Ctrl＋點選多個物件（3D 畫面與選集樹）、用選取方塊拖曳選取區域、量測物件表面兩點距離（含 ΔX/ΔY/ΔZ），以及群組的顯示／隱藏／只顯示這組。
- 群組統計：各類別數量，以及各管徑直管的支數與總長度。

### 3. 調整模型（在畫面上試改）

調整只改變檢視器裡看到的（以及從檢視器匯出的）結果，不會動到 Navisworks 模型。

- **閥門**（含控制閥、安全閥）：改 Face to Face、管徑與位置。只有本體伸縮，閥桿、手輪、致動器不變形；套焊閥門的承插口長度不變。網格會拆成部件，可個別改尺寸與移動。
- **管件**（直管、彎頭、法蘭、盲法蘭、三通）：改管徑（0.25"～62" 標準清單）、變徑三通的支管徑、位置、90° 彎頭 1.5D／2.0D 與中心至端面、法蘭長度、盲法蘭厚度、三通主管 Face to Face 與支管長度。截面保持圓形，保溫厚度不變。
- **保溫厚度**：直管、管件、閥門、異徑管、Cap、支管座、儀表等；輸入 0 表示拆掉保溫。
- **批次調整**整組物件（樹節點、來源檔、多選或框選），例如把所有 2" 管改成 3"，或統一某條管線的保溫厚度。

### 4. 匯出給 CAD 與其他工具

- **3D DXF**（R12，單位 mm 或 m）：真實或擬合的幾何，*包含你的調整*，寫成 Polyface Mesh；圖層依類別、來源檔或管線號，保溫另放 `-INSUL` 圖層；每個物件一個圖塊，所有屬性寫成隱藏的圖塊屬性。在 AutoCAD 開啟後可另存 DWG。
- **在 AutoCAD 轉成 3D 實體**：載入 `tools/nw-mesh2solid.lsp` 並執行 `NWSOLID`，把每個圖塊的網格轉成 3D 實體（需完整版 AutoCAD 2015 以上）。
- **2D DXF**：上視圖、四向立面或目前視角，只畫管線雙線與中心線（`CENTER` 線型），不畫保溫。
- **管線支撐圖**（Info 頁，初版）：點選支撐的任一零件，把整組支撐排在 A3 圖紙上（含資訊欄、版次表、LOCATION 位置圖與 NOTE），和 3D 模型並排預覽：俯視、前視、右側視（第三角法）加 45° 立體圖，隱藏線畫虛線，可調 Volume 內的管子、CRADLE 與結構畫假想線，並標出由網格量得的主要尺寸；可列印、存成 PDF，或下載 DXF（1:1，真正的圓／橢圓與可編輯的尺寸）。
- **Nozzle & Platform**（Info 頁）：把直立儲槽或臥式容器（例如熱交換器、帶直筒的冷凝器）畫成一張 A3 或 A1 的 Nozzle Orientation 與平台圖。俯視圖依高程切成上下層，立面方向自選，標出方位角、標高、平台角度（臥式容器標距鞍座的軸向距離與端視圖角度），並附 Nozzle、平台、爬梯表；分界以半透明 Volume 顯示在模型上，圖紙即時預覽，可列印、存成 PDF 或下載 DXF。
- **管線平面圖**（平面圖頁，初版）：一次規劃整個區域或建築：自動找出柱子與樓層，沿柱線切成多個 Volume（可自己調整），也可以自訂範圍、指定要切幾張，每個 Volume 是一張 A1 俯視圖，畫出結構、設備、管線與支撐，並自動帶入圖號、相鄰與上下層圖號、索引圖；每張含柱線與柱號、PipeRun、設備、儀控（圓圈）與支撐（可選）標註（自動避開圖面）、保溫外緣、尺寸與四周連接資訊；另有每個區域一張的 **Volume Index**，在整場底圖上標出每個 Volume 的框線與（最上層的）圖號；可一次列印全部成一份 PDF，或下載全部分圖層 DXF 的 ZIP。
- **Volume 總表**（平面圖頁）：把各區平面圖的 Volume 集中成一個 `.boxes.json` 檔（含資訊欄與 LOGO），整廠可以一次規劃一區。不載入模型也能在 3D 看到全部 Volume，相鄰圖號與全廠 KEY PLAN 由座標算出，共用的面會吸附並一起移動，範圍可以拆開、合併、刪除與復原，也可以歸成區域，共用圖號與圖名規則（前綴、流水號、後綴，自動或手動），表格列出大小、相鄰圖號與問題（可匯出 CSV）。
- **重建參數**（`reconstruction.json`）：每個物件的種類、管徑、長度、斷面、位置，以及擬合的圓柱／方塊參數，單位為公尺，可供參數化建模使用。

不直接輸出 DWG，因為寫 DWG 需要付費函式庫（ODA Drawings SDK 或 Autodesk RealDWG）；DXF 在 AutoCAD 開啟後另存 DWG，結果相同。

## 快速開始

1. **編譯並安裝**（Windows，先關閉 Navisworks）：必要時修改 `build.bat` 的 `NAVIS_ROOT`，然後執行
   ```
   build.bat install
   ```
   會用 .NET Framework 內建的 `csc.exe` 編譯（不需 NuGet、不需 Visual Studio），並安裝成使用者層級的 bundle：`%APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle`。
2. **匯出**：重新啟動 Navisworks，選取物件（或選一個集合），按「**增益集 › 匯出屬性**」，選擇選項並輸入檔名。
3. **檢視**：開啟 `viewer/index.html`，匯入匯出的檔案或資料夾。
4. **之後更新**：雙擊 `update.bat`（從 GitHub 更新 `main`；只有原始碼有變動且 Navisworks 沒在執行時才重新安裝外掛；最後開啟檢視器）。

支援版本：Navisworks Manage／Simulate 2021、2022、2023。每個版本需要各自的 DLL，`build.bat` 會替每個找得到 API DLL 的版本各編一份。要給沒有 Git 的人使用，執行 `build.bat package`，把 `dist\NavisPropertyExport.zip` 給對方（見 [docs/manual.zh-TW.md](docs/manual.zh-TW.md#2-安裝) 第 2 節）。

## 疑難排解

完整表格見 [docs/manual.zh-TW.md 第 5 節](docs/manual.zh-TW.md#5-常見錯誤與排除)。最常見的情況：

- 找不到 `csc.exe` 或 `Autodesk.Navisworks.Api.dll`：修改 `build.bat` 開頭的 `CSC`／`NAVIS_ROOT`，或把 API DLL 複製到 `api\<年份>\`。
- 編譯錯誤 `CS1061`（API 成員名稱不符）：執行 `powershell -ExecutionPolicy Bypass -File tools\dump-api.ps1`，把 `tools\api-members.txt` 提供給開發者。
- 按鈕沒出現：用 `build.bat install` 安裝（`%APPDATA%\Autodesk Navisworks Manage 2023\Plugins` 不會被載入），重新啟動 Navisworks，並到「增益集」頁籤或其中的 External Tools 下拉選單找。
- 複製 DLL 失敗：先關閉 Navisworks，執行中會鎖住 DLL。

## 目錄結構

| 路徑 | 用途 |
|---|---|
| `src/` | 外掛原始碼（C# 5）：命令與對話框、讀取屬性、JSON／CSV 輸出、模型樹、選集、透過 COM API 匯出網格。 |
| `build.bat`、`bundle/` | 編譯腳本與 Autodesk ApplicationPlugins bundle 設定檔。 |
| `update.bat` | 從 GitHub 一鍵更新。 |
| `viewer/index.html` | 離線 WebGL2 檢視器（單一檔案）。 |
| `tools/nw-mesh2solid.lsp` | AutoLISP 指令 `NWSOLID`，把匯出的網格轉成 3D 實體。 |
| `tools/dump-api.ps1` | 列出 Navisworks API 成員名稱，協助排除編譯錯誤。 |
| `meshtest/` | 獨立的小外掛，在新電腦上測試能否取得網格。 |
| `docs/manual.zh-TW.md` | 完整使用手冊（繁體中文）。 |
| `docs/TODO.md` | 目前狀態、待辦與已知限制。 |

## 限制

- 外掛與檢視器的介面是繁體中文。
- 以 Navisworks Manage 2023 開發；2021、2022 版可以編譯，但還沒在實機執行過；檢視器在 Chromium 測試過，部分外掛功能還在等實機驗證（見 `docs/TODO.md`）。
- 沒有網格時，形狀由外框與屬性推測，旋轉或特殊的零件可能退回方塊。
- 沒有顏色資料的舊匯出，少數零件辨識不出保溫（Coupling、盲法蘭、部分 1 吋彎頭與小閥門）。
- 檢視器的調整目前不會保存到下次開啟；要保留請匯出 DXF 或重建參數。
- 2D DXF 不消除隱藏線。
