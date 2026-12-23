# Navisworks Property Export Plugin：完整使用手冊

功能概覽見 [README.zh-TW.md](../README.zh-TW.md)（[English](../README.md)）。本手冊包含編譯、安裝、使用、輸出格式、疑難排解與檢視器每個選項的細節。

把 Navisworks Manage／Simulate（2021～2023）中**選取物件**的所有屬性匯出成 `properties.json`（完整資料）與
`summary.csv`（屬性結構摘要）。用途是探索 Intergraph Smart 3D 發佈的模型裡實際有哪些屬性。

- 只讀取，不修改模型。
- 完全沒有網路連線程式碼，專案資料不會離開電腦。
- 只用 .NET Framework 內建組件與 Navisworks 的 `Autodesk.Navisworks.Api.dll`；C# 5 語法，可用 Windows 內建 `csc.exe` 編譯。

## 0. 更新（已用 git clone 的電腦）

雙擊 `update.bat`：從 GitHub 的 main 更新（只做 fast-forward，不會覆蓋本機修改），並檢查外掛有沒有更新：自上次安裝後 `src`、`build.bat`、`bundle` 有變動（或從未安裝過）時，會自動執行 `build.bat install`；**若偵測到 Navisworks 正在執行（`Roamer.exe`），就跳過安裝並提示**（DLL 被鎖住），關閉 Navisworks 後再雙擊一次即可。最後自動用預設瀏覽器開啟 `viewer/index.html`。上次安裝的版本記在 `bin\installed-commit.txt`。

## 1. 編譯

1. `build.bat` 會替 2021、2022、2023 各編一份 DLL，每版依序從下列位置找該版的 API DLL，找不到就跳過該版：
   - `api\2021\`、`api\2022\`、`api\2023\`（專案資料夾內，自行建立；不會進 Git）：從別台電腦的 Navisworks 安裝資料夾複製 `Autodesk.Navisworks.Api.dll`、`Autodesk.Navisworks.ComApi.dll`、`Autodesk.Navisworks.Interop.ComApi.dll` 三個檔案
   - `C:\Program Files\Autodesk\Navisworks Manage <年份>`，再來是 `Navisworks Simulate <年份>`

   安裝在其他位置時，改 `build.bat` 開頭的 `NAVIS_ROOT`；`CSC` 是編譯器路徑 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`。
2. 在專案資料夾執行（CMD）：
   ```
   build.bat
   ```
3. 成功後產出 `bin\v18`、`bin\v19`、`bin\v20`（2021、2022、2023）底下的 `NavisPropertyExport.dll`。

## 2. 安裝

**優先：使用者層級 bundle（不需系統管理員權限）**

Navisworks 不會掃描 `%APPDATA%\Autodesk Navisworks Manage 2023\Plugins`，要用 ApplicationPlugins bundle。
編譯並安裝（先關閉 Navisworks）：
```
build.bat install
```
會建立：
```
%APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle\PackageContents.xml
%APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle\Contents\v20\NavisPropertyExport.dll   （2021＝v18、2022＝v19）
```
`PackageContents.xml` 來自 `bundle\PackageContents.xml`。

**支援版本**：Navisworks Manage／Simulate 2021（`Nw18`／`v18`）、2022（`Nw19`／`v19`）、2023（`Nw20`／`v20`）；Freedom 不支援外掛。.NET API 只在同一個主版本內相容，所以每版各有一份 DLL，放在同一個 bundle，Navisworks 只載入自己那一份。2021、2022 只確認能編譯，尚未實機驗證。要再加版本：在 `build.bat` 加一行 `call :build` 與 `:filldll` 的對應，並在 `PackageContents.xml` 加一段 `Components`（2024＝Nw21／v21、2025＝Nw22／v22、2026＝Nw23／v23）。

**給沒有 Git 的同事**：執行
```
build.bat package
```
會產生 `dist\NavisPropertyExport.zip`（外掛 bundle、檢視器、安裝說明 `INSTALL.txt`）。同事不需要 Git 或編譯，照 `INSTALL.txt` 把 `NavisPropertyExport.bundle` 放進 `%APPDATA%\Autodesk\ApplicationPlugins` 即可。打包前確認畫面沒有出現 `[WARN] This package does NOT work in Navisworks: …`，出現代表缺那幾版的 API DLL。

**備選：系統層級（需系統管理員權限）**
```
C:\Program Files\Autodesk\Navisworks Manage 2023\Plugins\NavisPropertyExport\NavisPropertyExport.dll
```
資料夾名稱必須與 DLL 檔名（不含副檔名）相同。

安裝後**重新啟動 Navisworks**，按鈕會在「增益集」頁籤（中文介面可能叫「工具增益集 1」）。

## 3. 使用

1. 開啟模型，在模型樹或畫面選取物件（也可以不選，改用選集當範圍）。
2. 到「增益集（Add-ins）」頁籤，點「匯出屬性」（可能在 External Tools 下拉選單內）。
3. 選擇**匯出範圍**：「目前選取」或文件裡的任一個選集／搜尋集（只匯出該集合的成員，大廠區的檔案會小很多）；再選「只匯出範圍內的物件」或「包含所有子物件」，以及篩選選項（前兩個預設勾選）：
   - **只匯出有 SP3D 屬性的節點**：略過沒有 `SP3D` 類別的節點（例如 Smart 3D 物件底下的純幾何葉節點）。
   - **略過材料、幾何旗標、TimeLiner 類別**：不輸出 `LcOaExMaterial`、`LcOpGeometryProperty`、`LcOdpTimeLinerProperty`；`LcOaNode`（名稱、類型、來源檔案、圖層）和 `SP3D` 會保留。
   - **同時匯出網格**（預設關閉）：另外輸出 `名稱.meshes.bin` 與 `名稱.meshes.json`（真實三角網格，供網頁檢視器使用）。需要重新編譯（`build.bat` 會多參考兩個 ComApi DLL）；檔案較大、較慢。
   - **同時匯出選集與搜尋集的成員**（文件有集合時預設勾選）：每個集合記下它包含哪些匯出物件，供檢視器使用（檢視器的集合清單目前先不顯示）。搜尋集會在匯出時重新搜尋一次。
4. 展開後超過 5000 個物件會先詢問是否繼續。
5. 在「另存新檔」視窗選資料夾並**輸入名稱**（預設為模型檔名，不需副檔名）。輸出檔名 = 名稱 + 固定後綴：`名稱.properties.json`、`名稱.summary.csv`（勾選網格時另有 `名稱.meshes.json`、`名稱.meshes.bin`），放在所選資料夾；任何一個已存在會列出並詢問是否覆蓋。輸入 `abc.json` 或 `abc.properties.json` 都會取 `abc` 當名稱。
6. 匯出中可按「取消」；取消或失敗不會留下殘缺檔案。
7. 完成後顯示物件數、屬性類別數、耗時與檔案位置。

## 輸出格式

**名稱.properties.json**（UTF-8，不含 BOM；`meta` 在勾選網格時多 `meshIndexFile`、`meshBinFile` 記錄對應的網格檔名）
```
{
  "meta": { "formatVersion": 2, "exportedAt", "sourceFile", "modelUnits", "unitsToMeters", "scope",
            "includeDescendants", "scannedCount", "onlySp3dNodes", "skipBuiltInCategories" },
  "items": [ {
    "index",   // 實際寫出的順序，從 0 開始
    "path": ["根", ..., "物件"],
    "displayName", "classDisplayName", "hasGeometry",
    "node": 12,          // 模型樹節點編號（tree[] 的 id）
    "model": 0,          // 來源檔（models[] 的 index）
    "guid",              // InstanceGuid（有才寫）
    "color": "#8a8a8a", "transparency": 0,          // Navisworks 目前的顏色與透明度（0＝不透明）
    "originalColor", "originalTransparency",        // 只有被外觀設定覆寫過才寫：檔案原本的顏色
    "boundingBox": { "min": {x,y,z}, "max": {x,y,z} }  // 無外框時為 null
    "categories": [ { "displayName", "name",
       "properties": [ { "displayName", "name", "displayValue", "valueType", "value" } ] } ]
  } ],
  "itemCount": 123,  // 實際寫出的物件數（篩選後，放在 items 之後）
  "bounds": { "min": {x,y,z}, "max": {x,y,z} },     // 所有匯出物件的外框（模型單位）
  "models": [ { "index", "fileName", "sourceFileName", "units", "unitsToMeters", "node" } ],   // 來源檔（NWC、DWG…）
  "tree": [ { "id", "p", "name", "cls", "item", "model", "hidden" } ],  // 模型樹：匯出物件與所有上層節點，p＝父節點（根為 -1）
  "selectionSets": [ { "name", "folder": ["資料夾"…], "type": "selection|search", "unmatched", "items": [index…] } ]
}
```
- `formatVersion` 2 起才有顏色、模型樹、來源檔、選集與 `bounds`；舊檔仍可載入（檢視器退回類別色、依 `path` 建樹）。
- 顏色：物件本身沒有幾何時取第一個有幾何的子孫。`tree` 的 `item` 是該節點被匯出時的 `index`，`model` 表示該節點是某個來源檔的根節點，`hidden` 是匯出時在 Navisworks 被隱藏。
- 選集成員是幾何子節點時對到最近的匯出上層；成員是上層節點（例如管線號）時展開成底下所有匯出物件；對不到任何匯出物件的成員數記在 `unmatched`。
- `value` 是原始型別的值（數字、布林、字串、座標物件或 null）；`DoubleLength` 為模型單位的原始數字，單位見 `meta.modelUnits`。
- 某欄位讀取失敗時，該處會多一個 `"error"` 欄位，其餘繼續匯出。

**名稱.meshes.json / 名稱.meshes.bin**（只在勾選「同時匯出網格」時產生）

- `meshes.json`：`{ format, binFile, modelUnits, unitsToMeters, origin:{x,y,z}, itemCount, items:[ {i, o, v, t, c} ] }`。`i` = 對應 `properties.json` 的 `index`；`o` = 該物件在 `meshes.bin` 的位元組位置；`v` = 頂點數；`t` = 三角形數；超過單物件上限（20 萬三角形）時多 `truncated: true`。物件內有不只一種顏色時多 `c: [[起始三角形, "#rrggbb", 透明度], …]`（例如閥門手輪與閥體不同色），不同顏色的區段不共用頂點。
- `meshes.bin`（小端序）：每個物件一段，依序為 `v*3` 個 float32（世界座標減去 `origin`，單位同 `modelUnits`）與 `t*3` 個 uint32 索引（該物件內的頂點編號）。相同座標的頂點已合併。
- 物件本身沒有幾何時（例如 Geometry Group 節點），會合併其子孫幾何節點的網格；沒有任何幾何的物件不會出現在 `items`。

**名稱.summary.csv**（UTF-8 含 BOM，Excel 可直接開啟）

欄位：類別名稱、類別內部名稱、屬性名稱、屬性內部名稱、出現次數、範例值1~3。
以「類別內部名稱 + 屬性內部名稱」分組（被略過的類別不計入）；範例值為前 3 個不重複且非空的顯示字串。
以 `=`、`@` 開頭的值前面會加 `'`，避免 Excel 當成公式。

## 4. 移除

關閉 Navisworks，刪除 `%APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle` 資料夾（若曾裝在系統層級，也刪除該 `Plugins\NavisPropertyExport`），重新啟動即可。

## 5. 常見錯誤與排除

| 現象 | 原因／處理 |
|---|---|
| `build.bat` 說找不到 `csc.exe` | 確認 `CSC` 路徑；32 位元系統改用 `Framework` 而非 `Framework64`。 |
| 說找不到 `Autodesk.Navisworks.Api.dll` | 修改 `NAVIS_DIR`，指到實際安裝資料夾。 |
| 編譯錯誤 `CS1061 … does not contain a definition for …`（API 成員名稱不符） | 執行 `powershell -ExecutionPolicy Bypass -File tools\dump-api.ps1`，把產生的 `tools\api-members.txt` 提供給開發者核對。原始碼中標示「【不確定】」的地方最可能出問題，例如 `BoundingBox()` 是方法或屬性、`VariantDataType` 成員名稱。 |
| 編譯錯誤 `CS1056` 或中文亂碼 | 原始檔須為 UTF-8，`build.bat` 已加 `/codepage:65001`；不要用其他編碼另存。 |
| 外掛沒出現 | 1) 是否用 `build.bat install` 安裝成 bundle（不要放 `%APPDATA%\Autodesk Navisworks Manage 2023\Plugins`，那個路徑不會被載入）；2) bundle 的 `Contents` 裡有沒有你那一版的資料夾（2021＝v18、2022＝v19、2023＝v20）；3) 是否重啟過；4) DLL 是否被封鎖；5) 到 Navisworks 的 Options → Developer／Plugins 相關設定查看載入狀態（【不確定】位置依版本而異）。 |
| 載入時出現版本／BadImageFormat 錯誤 | Navisworks 為 64 位元，本專案以 `/platform:x64` 編譯；確認 `api\<年份>` 裡放的是該年份的 DLL，且機器安裝 .NET Framework 4.8。 |
| 更新 DLL 時複製失敗 | Navisworks 執行中會鎖住 DLL，先關閉。 |
| 「Add-ins」頁籤沒有按鈕但外掛已載入 | 按鈕可能在 External Tools 下拉選單內。 |
| 同時選父子節點並勾「含子物件」時筆數偏多 | 去重依賴 `ModelItem` 的相等比較（【不確定】），見 `docs/TODO.md`。 |

## 6. 網頁檢視器：Navisworks Model Review/Revise（`viewer/index.html`）

單一 HTML 檔，**離線**，不載入任何外部資源（無 CDN、無網路請求），資料只留在瀏覽器分頁內。
用 Chrome／Edge 直接雙擊開啟，按「匯入檔案」或「匯入資料夾」，或把檔案／資料夾拖進去。
需要 WebGL2（Chrome／Edge／Firefox 近年版本皆可）。載入時畫面中央顯示進度條（讀取檔案 MB 數 → 解析 → 建立場景 → 辨識保溫層 n／N 個物件 → 建立繪圖資料），載入後會自動縮放到整個模型。

**真實網格（選用）**：匯出時若勾了「同時匯出網格」，載入時把 `名稱.properties.json`、`名稱.meshes.json`、`名稱.meshes.bin` 三個檔案**一起選取或一起拖放**（順序不拘），或直接選／拖放**整個資料夾**：同一資料夾有多組匯出時，依相同名稱前綴配對，載入修改時間最新的一組。瀏覽器的安全限制讓網頁無法只憑一個檔案去讀同資料夾的其他檔案，所以只選屬性檔時不會自動找網格，畫面上方會提示該一起選的檔名。舊版固定檔名（`properties.json`、`meshes.json`、`meshes.bin`）仍可載入。有網格的物件改畫真實形狀，沒有網格的仍用下面推測的形狀；「顯示」頁的「使用真實網格」可切換比較。網格是平面著色、雙面顯示；保溫殼等半透明效果只存在於推測形狀。

- 直管用屬性 `Length` + 管徑（NPD 換算外徑；有保溫時含保溫）畫成圓柱，**包含斜管**：由外框邊長解出方向，再用「兩端要接上同一 Pipeline 的相鄰管件」判斷正負號。- 彎頭（`Direction Change`，90°／45°）畫成沿圓弧掃掠的彎管：兩端都接直管時，用兩個直管端點與管軸方向直接算出彎曲半徑；只有一端接直管時，用 ShortCode 的角度，再搜尋彎曲平面與半徑讓彎管外框吻合彎頭外框。
- 三通（Tee）：用外框 + NPD + 相鄰直管端點，求出主管軸向與支管方向，畫成主管圓柱加支管圓柱（變徑三通的支管用 NPD 的第二個尺寸）。
- 異徑管（Size Change / Swage Nipple）：畫成截頭圓錐，兩端直徑來自 NPD；大小端由相鄰物件（直管、法蘭、閥門等）的 NPD 投票判斷，判斷不出時畫成平均直徑的圓柱。小端若接有同軸圓柱，偏心異徑管會依其中心線偏移。
- 閥門（近似）：以相鄰物件投票求出流向軸，畫成閥體圓柱加兩端法蘭盤、閥桿與手輪；法蘭、聯結器等等截面管件畫成實心圓柱。彎頭的端點也會取自相鄰法蘭、異徑管等非直管物件。
- 設備外框近似圓柱時畫成圓柱，其餘物件畫成外框方塊。
- 保溫不透明度：「顯示」頁的「保溫不透明度」滑桿（0.05～1，預設 0.28）可調整半透明保溫殼的透明度，真實網格即時生效，數值會記在瀏覽器裡。半透明面每個像素只疊最前面一層，後方的保溫殼不會因繪製順序跑到前面的管線上；調到 1 時與實心物件的遮擋相同。
- 控制閥、安全閥：ShortCode 是空的儀表閥各自獨立成類別（可單獨開關）。安全閥（粉紅以外的金黃色）以名稱位號 PSV／PRV／TSV＋數字，或描述含 Relief／Safety 辨識，例如 PSV-2361A；控制閥（粉紅色）以名稱位號（字母以 V 結尾，如 LV-、FV-）或描述含 Valve 辨識，例如 LV-1282A。形狀與調整功能同一般閥門。
- 儀表：ShortCode 為空的儀表元件（變送器、壓力計、流量元件、液位計，如 FT-1283A、PG-2361A、LG-2361A）獨立成「儀表」類別（黃綠色，可單獨開關）；以描述 CTCITransmitter／CTCIGauge／CTCICylinder／CTCILGPart 開頭，或名稱符合 ISA 位號（測量變數 F P T L A M W D Q 開頭、功能字母 E I T G S C Y Z 結尾）辨識。
- 閥門調整（初步）：點選閥門（含控制閥、安全閥）後，右側「調整」可改 Face to Face、管徑（吋，如 2"、3"、4"、16"）與整體位移（mm）。Face to Face 只動本體零件，閥桿、手輪、致動器完全不動也不變形（套焊小閥門的承插端、管段、保溫環常和閥帽延伸段連成同一個部件：靠管線的部分跟著拉長，閥帽方向不動，中間漸變；描述含 SW 的套焊閥門會自動找出兩端承插口，承插口長度不變、整段平移，只拉長閥體與承插口之間）；改管徑時本體橫向兩軸同比例縮放（截面保持圓形），其他零件只整個抬高。載入真實網格時，物件會依連通關係拆成「部件」（保溫殼、手輪、閥桿、方塊…），點部件可單獨改尺寸（圓柱＝高與直徑、方塊＝長寬高）與移動，所選部件會高亮。選取物件時在其原點（SP3D Location，沒有就用外框中心）畫出座標軸（紅 X、綠 Y、藍 Z）。有保溫的閥門另有「保溫厚度」（mm），見下方保溫厚度調整。調整只存在畫面，相鄰管件不會跟著動；匯出的參數會附上 edit 欄位。
- 管件調整（初步）：點選直管、彎頭、法蘭、盲法蘭或三通後，右側「調整」可改管徑（吋，下拉選單固定為 0.25～62 吋的標準清單，閥門也相同；顯示對應外徑 Ø mm；變徑三通另有支管徑）與整體位移 ΔX／ΔY／ΔZ（mm），標題列有紅字的「全部重設」（按下後會先確認才清除）。每個點只改離中心線（直管與法蘭＝直線、彎頭＝圓弧、三通＝主管＋支管）的垂直距離，截面保持圓形；管壁依外徑比例縮放，保溫與法蘭盤外緣平移外徑半徑差，所以保溫厚度不變、仍是半透明。長度、端點位置不變，相鄰管件不會跟著動。90° 彎頭另有「彎頭 D 數」（1.5D／2.0D，預設 1.5D，彎曲半徑＝D 數 × 名義管徑）與「中心至端面」距離（mm）：兩管中心線交點與兩端方向不動，端面沿管軸前後移；改管徑時保持 D 數（直接輸入距離則顯示「自訂」並沿用該比例）。法蘭可改「長度」（焊接端到法蘭面，法蘭面與法蘭盤不動、只伸縮頸部）；盲法蘭可改「厚度」（貼著相鄰零件的面不動，外側保溫跟著平移）；三通可改「主管 Face to Face」（支管位置不動，兩側依原比例伸縮）與「支管中心至端面」（主管外表面以外的支管伸縮）。中心線取自擬合形狀（三通的主管軸與支管方向另由外框、Location 與網格判斷）；擬合不出中心線的物件（例如完全包在保溫裡的 1 吋承插彎頭）只能移動。
- 保溫厚度調整（初步）：有保溫的直管、彎頭、法蘭、盲法蘭、三通與閥門，「調整」裡多一列「保溫厚度」（mm，旁邊顯示原厚度）。保溫殼（法蘭外保溫、端面保溫圓片也算）離管中心線的距離加上厚度差，外緣外擴／內縮，管子本體不動；可和管徑一起改（新外徑＋新厚度）。輸入 0 表示拆掉保溫，該物件不畫保溫殼。三通主管保溫變厚時會凸出支管端面，支管端面位置不動；異徑管（同心／偏心）、Cap、Coupling、Swage Nipple、支管座、Blind Spacer、儀表等其他有保溫的物件，點選後「調整」面板只有保溫厚度與整體移動：保溫殼沿自己的表面往外擴（偏心異徑管也一樣），軸向取保溫殼外框兩邊相等的方向，所以端面長度不變。擬合不出中心線的管件（如 1 吋承插彎頭）也改用這個方法，結果較粗略。只對辨識得出保溫殼的物件有效。匯出重建參數的 edit 會附上 `insulationThicknessM`。
- 有保溫的管子與管件（直管、彎頭、三通、異徑管、閥門、法蘭等；依 Insulation Thickness）會畫成實心內層加半透明保溫殼，擬合不出而畫成方塊的管件也一樣，可用「顯示保溫層」開關。真實網格依每個三角形離管中心線的距離判斷哪些是保溫殼，只有保溫殼半透明，管子、閥體、法蘭、儀表本體都不透明。閥門以 Location＋流向軸當中心線（小口徑閥門的閥帽、比管子粗的閥體都維持實心）；小口徑彎頭以圓弧或兩端保溫圓環推出中心線，本體以外的零件整個半透明。
- 管支撐：依零件 Name 辨識外型並畫在外框內——L／C／H 型鋼（Name 內含斷面尺寸）沿最長邊擠出斷面、六角螺帽、肋板（三角板）、U 形螺栓（兩支桿＋半圓）、夾環與固定圓柱；灌漿墊、墊板、端板、托架等仍是方塊。零件沒有旋轉資訊，斷面朝向（L 的角落、C 的開口方向）一律取座標小的一側，斜向構件（外框比斷面大）退回方塊。
- 管支撐另有：通用 L 角鐵（沿最長邊擠出 L 斷面，板厚假設 6 mm）、半圓端板。Logical Support Component 是零厚度的邏輯物件，獨立成「邏輯支撐元件」類別，預設隱藏。
- 設備依名稱畫簡化外型：人形（Sixfootworker）、路燈（LP-）、直立容器（Aspects／D-xxx，管口與平台未畫）；其餘設備仍是方塊。
- 結構型鋼（Section Name 為 H／L／C）：用 Cut Length 與 Width／Depth 沿軸向擠出斷面（Depth 方向為腹板）；平面斜撐（外框一軸等於斷面尺寸）由 L|cosθ|+c|sinθ| 解出角度並畫成斜向擠出。斜撐只能判斷是兩條對角線之一，先看端點接得上哪條，接不上或兩條都接得上時可點選後按「換另一條對角線」。
- 結構附屬：欄杆（直線、斜向樓梯側、轉角 L 形；立柱＋上扶手＋中橫桿）、樓梯踏步（實心階梯塊）、樓梯斜梁（平行四邊形斷面）、直爬梯（兩側桿＋踏棍，護籠未畫）。斜向構件的上升方向無法判斷，預設高端在座標大的一側，點選後可在右側面板按「反向」；轉角欄杆的轉角位置也是假設。
- GenericElement 獨立成「輔助線／點」類別：外框兩軸為 0 的畫成線段、三軸為 0 的畫成點；一軸為 0 的薄片維持方塊。
- 上方工具列：最上面是分頁「檔案」「常用」「顯示」，點分頁切換下面的功能頁；按右端「▴」或雙擊分頁可收合成只剩分頁列（點分頁再展開，狀態記在瀏覽器）。視窗太窄放不下時，功能頁可左右捲動。
  - 檔案：匯入檔案／匯入資料夾、匯出 3D DXF（單位、圖層）、匯出 2D DXF（視圖、其他外框）、匯出重建參數。
  - 常用：重設視角、縮放至全部（有離群物件時才出現）、旋轉軸心、框選、量距，只畫線框／顯示保溫層／原色切換，以及「選集樹」（左側）與「物件屬性」（右側）兩個面板的顯示切換（底色亮起＝開啟；隱藏面板後 3D 畫面會補滿，狀態記在瀏覽器）。
  - 顯示：類別開關（附數量）、使用真實網格、光影、保溫不透明度、圓周分段、近／遠截面、來源檔、主題。
- 主題（「顯示」頁的「介面」群組）：「跟隨系統」（預設，依 Windows／瀏覽器的亮暗設定）、「亮色」、「暗色」，連同 3D 畫面底色一起切換，設定記在瀏覽器。
- 「旋轉軸心」（「常用」頁）：預設固定在目前位置；選「點選物件時設為軸心」則每次點選都以該物件中心為軸心；也可按「設為軸心」（以選取物件為軸心）或「軸心回場景中心」，雙擊物件同樣會設為軸心。拖曳旋轉時畫面中心會顯示紅色十字標示軸心，可在同一處關閉。
- 「圓周分段」選項（「顯示」頁；低 12／中 24／高 48／極高 96，預設 24）：控制圓柱、彎管、異徑管、三通的多邊形數，切換時即時重建。分段越高越圓，但繪製越慢（極高約 4 萬面以上，拖曳會明顯變慢）。依種類上色（直管、管件、閥門、設備、結構、管支撐、Port、維修空間），可在「顯示」頁個別開關。
- 操作：左鍵拖曳旋轉、Shift＋拖曳或右鍵平移（鍵盤 W／A／S／D 也可平移，按住 Shift 加速）、滾輪縮放、點選看屬性、雙擊聚焦。放大到離軸心很近時，滾輪會改成整個相機往前走，可以穿過平台、樓板等物件。
- 截面（「顯示」頁，仿 Navisworks「檔案選項 › 剔除 › 截面」）：近截面「自動」依視距調整；「固定」時離相機比距離（公尺）近的部分都會被截掉，用來看平台下方等被遮住的物件。遠截面「固定」時比距離遠的部分不畫。距離欄位上可用滾輪按比例調整，設定記在瀏覽器（localStorage）。匯入新檔案與按「重設視角」時近／遠截面都會切回「自動」（距離數值保留），避免沿用上一個模型的固定截面而畫面整片黑。
- 版面：標題「Navisworks Model Review/Revise」在分頁列最左邊；左側欄整欄是選集樹，右側是選取物件的屬性面板，兩者都可在「常用」頁切換顯示。未載入網格或網格對不上時，警告顯示在 3D 畫面上方。滑鼠操作說明在分頁列右端；較長的說明都收在圓圈問號（?）圖示，滑鼠移上去或點一下即顯示，點其他地方或按 Esc 關閉。
- 右側面板顯示擬合結果與解析後的屬性（管徑、長度、斷面、重量、位置），以及來源檔與 Navisworks 顏色（新版匯出才有）。
- 顏色：預設依類別上色；「常用」頁的「原色」切換成 Navisworks 的顏色與透明度（外掛 formatVersion 2 匯出才有，舊檔仍用類別色並提示），設定記在瀏覽器。透明物件畫在半透明層；同一物件內不同顏色的零件（例如閥體與手輪）依網格的顏色分段上色。保溫殼的半透明仍由「保溫不透明度」控制。
- 選集樹（左側欄）：和 Navisworks 一樣的樹狀結構（檔案 › 區域 › 管線號 › 管件），勾選框顯示／隱藏整個節點，點名稱選取整組，點單一物件看屬性；在畫面上點物件時樹會展開到該物件。一開始只有一條路徑的上層會自動展開；Navisworks 裡隱藏的節點一開始也隱藏。舊檔沒有節點編號，改依路徑名稱建樹（同名群組合併）。
- 來源檔（「顯示」頁的「來源檔」按鈕，按下展開清單）：每個 NWC／DWG 一列，可勾選開關（例如只看某個專業），點名稱選取該檔所有物件；滑鼠停在上面顯示原始檔（SourceFileName）與單位。舊檔依路徑中的檔名推出。
- 搜尋（目前先不顯示）：比對名稱、路徑與所有屬性值（空白分隔＝全部要符合），結果選取成一組。集合清單（Navisworks 的選集與搜尋集、「存成集合」）目前先不顯示；匯出檔仍保留集合資料。
- 群組面板（點樹節點、來源檔或框選後，右側顯示）：「只顯示這組」「隱藏這組」「聚焦」「全部顯示」；**批次調整**管徑（可只改原管徑為某尺寸的物件，例如把 2" 全改 3"）與保溫厚度（改了就直接套用；物件的值不一致時顯示「不同」）、整體移動（按「套用」），或「清除調整」，只套用到可調整的物件並回報略過幾個；**統計**各類別數量與各管徑直管的支數、長度（m）。
- 框選與量距（「常用」頁切換）：「框選」時左鍵拖曳出矩形，外框中心在框內的顯示中物件成為一組；「量距」時在物件表面點兩下，顯示距離與 ΔX／ΔY／ΔZ（mm，真實網格含調整後的形狀），Esc 清除。
- 單位：新版匯出用 `meta.unitsToMeters` 換算，舊檔依 `modelUnits` 名稱；不認得的單位當作公尺並在畫面上方提示。
- 載入：先只讀屬性檔，用外框與屬性擬合的形狀立刻畫出整廠，網格在背景讀取並辨識保溫層（右下角小進度框，期間可操作），完成後自動換成真實形狀。
- 「檔案」頁的「重建參數」會輸出 `reconstruction.json`：每個物件一筆，單位統一為公尺／公斤，含種類、管徑（含外徑換算）、長度、型鋼斷面、位置、外框、擬合的圓柱（含方向單位向量與起訖端點）或方塊參數，可直接餵給之後的參數化畫布。
- 「3D DXF」（「檔案」頁；單位可選 mm／m，寫入 `$INSUNITS`；圖層可選依類別、來源檔或管線號）：把目前畫面上的模型輸出成 AutoCAD 可開的 `名稱.dxf`（DXF R12 文字格式，開啟後可另存 DWG）。
  - 幾何：有網格用真實網格，否則用擬合形狀；**包含檢視器裡的調整**（閥門 Face to Face、管徑、位移、部件）。寫成 Polyface Mesh，物件內依連通區塊拆開，頂點依座標去重。
  - 圖層預設依類別：`NW-PIPE`、`NW-FITTING`、`NW-VALVE`、`NW-CONTROL-VALVE`、`NW-SAFETY-VALVE`、`NW-INSTRUMENT`、`NW-EQUIPMENT`、`NW-STRUCTURE`、`NW-SUPPORT`…；保溫殼另放 `NW-<類別>-INSUL`，方便在 AutoCAD 關閉保溫層。顏色為 BYLAYER（最接近類別色的 AutoCAD 色號）。選「來源檔」時圖層為 `NW-<檔名>`，選「管線號」時為 `NW-<Pipeline>`（沒有管線號的物件用類別圖層）。開著「原色」時每個物件另帶 Navisworks 顏色（最接近的 AutoCAD 色號）。
  - 每個物件一個圖塊（`NW<編號>_<名稱>`，基準點＝外框中心），插在原座標；屬性寫成隱藏的圖塊屬性：`NW_INDEX`、`NW_NAME`、`NW_KIND`、`NW_PATH`、SP3D 等類別的所有屬性（名稱轉成大寫英數標籤，例如 `INSULATION_THICKNESS`），有調整的物件另有 `NW_EDIT`（例如 `NPS 16->12; FtF x1.5`）。中文以 `\U+XXXX` 寫入，AutoCAD 會顯示成原本的字。
  - 只匯出畫面上看得到的物件（類別開著、沒被選集樹／來源檔／群組面板隱藏）；關掉「顯示保溫層」就不匯出保溫殼。
  - **轉成 3D 實體**：在 AutoCAD 載入 `tools/nw-mesh2solid.lsp`（指令 `APPLOAD` 選檔按「載入」，或把檔案拖進繪圖區），再輸入 `NWSOLID`；完成時指令列顯示 `NWSOLID done: … converted to 3D solids …`（按 F2 看完整紀錄）。每個圖塊裡的 Polyface 會用 entmake 建成網格物件（MESH）→ `CONVTOSOLID` 轉成 3D 實體並放回圖塊（不用 `MESHSMOOTH`：它會跳出確認對話框，在腳本裡被取消）。轉成功後選一個物件按 `LIST`，或 `BEDIT` 打開圖塊，可看到 3D 實體（3DSOLID），圖層、屬性不變，可用 `U` 一次還原；不封閉（有破洞）的網格轉不成實體，保留網格，圖塊名稱存在 `!*NW-FAILED*`。需完整版 AutoCAD 2015 以上（LT 沒有 AutoLISP）。LNG-12514 樣本中約 2/3 的部件是封閉的。
  - **為什麼不直接輸出 DWG**：DWG 是 Autodesk 的封閉格式，沒有公開規格；要寫出 AutoCAD 能正確開啟的 DWG，必須使用付費函式庫——Open Design Alliance 的 ODA Drawings SDK（會員年費）或 Autodesk RealDWG（授權費），而且都是原生 DLL，與本專案「單檔離線網頁、外掛不用 NuGet／外部套件」的做法不合。DXF 是 Autodesk 公開的交換格式，AutoCAD 開啟後另存 DWG 即可，結果相同。市售的 AstraPlant DWG Exporter 轉 3D 實體時同樣需要安裝 AutoCAD。
- 「2D DXF」（「檔案」頁；按鈕旁選視圖：上視圖、南／北／東／西立面、目前視角）：把管線畫成 2D 平面圖或立面圖 `名稱.<視圖>.2d.dxf`（R12，Z＝0，座標為絕對座標），**只有雙線（管外徑輪廓）和中心線**，不畫保溫。
  - 做法：直管、彎頭、三通、法蘭、異徑管、閥門各自取中心線（直線／圓弧／主管＋支管）與外徑，正投影後雙線＝投影中心線往兩側平移半徑（等徑管的外形正好如此）；端面圓投影成直線、橢圓或整圓（管軸垂直圖面時畫圓＋中心十字）；彎頭平面平行圖面時寫成 ARC。法蘭盤用盤的外徑、頸部用管外徑；閥門只畫本體雙線（外徑～1.6 倍外徑），沒有閥門符號。包含檢視器裡的調整。
  - 上視圖：東為右、北為上；南立面＝從南往北看（東為右）；東立面＝從東往西看（北為右）；北／西立面反過來；立面高程為上。
  - 圖層：雙線 `NW-<類別>`，中心線 `NW-<類別>-CL`（CENTER 線型，`$LTSCALE` 10）；圖層依據與單位同 3D DXF。勾「其他外框」時設備、結構、支撐等畫投影外框。
  - 限制：不消除隱藏線（被遮住的管也會畫出來，可先用選集樹或群組面板隱藏）；推不出中心線的管件（Sweepolet、少數彎頭）略過，訊息列顯示數量。

限制：斜管的方向由外框解出，若管徑或 Length 與外框對不上（誤差超過約 3%）就退回方塊；斜管正負號若無相鄰管件可判斷，面板會標示「正負號不確定」；其他斜向物件（斜撐等）的外框比實際大，只能當粗略範圍；沒有旋轉資訊，擬合不出的管件（少數彎頭、Sockolet、PSV、盲板等）仍畫成外框方塊；閥門形狀只是近似；Port 與維修空間預設隱藏。

## 7. 網格匯出測試版（`meshtest/`，選用）

目前匯出只有外框與屬性，沒有幾何，所以檢視器只能猜形狀。`meshtest/` 是**獨立的最小測試版**（另一個 DLL、另一個 bundle，不影響「匯出屬性」），用來確認這台機器能不能透過 COM API 取得三角網格。

1. 編譯並安裝（需要 Navisworks 資料夾內有 `Autodesk.Navisworks.ComApi.dll` 與 `Autodesk.Navisworks.Interop.ComApi.dll`；路徑在 `build-meshtest.bat` 開頭的 `NAVIS_DIR`，預設 Manage 2023）：
   ```
   meshtest\build-meshtest.bat install
   ```
2. 重開 Navisworks，選 1～3 個物件（例如一支管托、一支管子），Add-ins 頁籤按「網格測試」，選輸出資料夾。
3. 會產生 `mesh-test.txt`（每一步成功或失敗、三角形數、外框比對）與 `mesh-test.obj`（網格，最多測 10 個有幾何的物件）。把 `mesh-test.txt` 傳回來即可判斷下一步。

測試版會用三種座標轉換（不轉換、平移在 13～15、平移在 4／8／12）各算一次外框，與 ModelItem 外框比較，報告哪一種吻合，並用最吻合的寫出 OBJ。只讀取、不修改模型。
