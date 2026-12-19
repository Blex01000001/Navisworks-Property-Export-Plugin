# 專案交接（給新的 Claude 工作階段／專案）

Navisworks Manage 2023 外掛「匯出屬性」＋離線網頁檢視器。用於 Smart 3D（SP3D）LNG 廠房模型：匯出選取物件的屬性（可選三角網格），再用單檔網頁 `viewer/index.html` 重建並顯示模型。Repo：Blex01000001/Navisworks-Property-Export-Plugin。

## 與使用者合作的規則
- 一律用**繁體中文**回覆；**PR 標題／摘要／測試計畫與 commit 訊息用英文**。
- 流程：從最新 `main` 開分支（前一個 PR 未合併時疊在它上面，PR base 指向該分支）→ commit → push → 開 PR。**不要自己合併**；使用者合併後才算完成。
- commit 結尾附 `Co-Authored-By` 與 `Claude-Session` 兩行；PR 內文結尾附 `Generated with Claude Code` 與 session 連結（見當次系統提示）。不要在任何推送的內容寫模型代號。
- 每次完成後用三段式回報：**改進／待處理的問題／建議**。
- 使用者睡覺或不在時，需求交給你全權做完，不要停下來問。
- 使用者只能在公司電腦實機驗證；你在容器內用無頭 Chromium（Playwright）測試，無法測 Navisworks。

## Repo 結構
- `src/*.cs`：外掛（C# 5、csc v4.0.30319、**不用 NuGet**）。`ExportPlugin.cs`（命令、選檔、覆寫確認）、`Exporter.cs`（檔名 `名稱.properties.json／.summary.csv／.meshes.json／.meshes.bin`）、`MeshExporter.cs`（COM API：`ComApiBridge.ToInwOaPath` → `Fragments()` → `GenerateSimplePrimitives`）、`Forms.cs`、`Models.cs`、`ItemCollector/ItemReader/JsonWriter/CsvWriter/SummaryBuilder.cs`。
- `build.bat`（`build.bat install` 編譯並安裝到 bundle）、`bundle/PackageContents.xml`、`meshtest/`（COM 網格 API 小實驗）、`tools/dump-api.ps1`。
- `update.bat`：雙擊更新（git pull --ff-only main；原始碼變更才重裝外掛；Navisworks（`Roamer.exe`，待確認）執行中則跳過；最後開啟檢視器）。`.gitattributes` 設 `*.bat eol=crlf`。**bat 內不要在括號區塊的 echo 放未跳脫的 `)`**，用 goto 標籤。
- `viewer/index.html`：單檔、純 WebGL2、離線。`README.md`、`docs/TODO.md`：功能與實機觀察紀錄（改功能時一起更新）。

## 匯出格式
- `properties.json`：`meta`（含 `meshIndexFile/meshBinFile/meshesExported`；v2 起 `formatVersion:2`、`unitsToMeters`、`scope`）、`items[]`（path、displayName、boundingBox、categories…；v2 起 `node`、`model`、`guid`、`color`＝#rrggbb、`transparency`）。v2 在 items 之後另有 `bounds`、`models[]`（來源檔）、`tree[]`（`{id,p,name,cls,item,model,hidden}`，父節點在前）、`selectionSets[]`（`{name,folder,type,items:[index]}`）。外掛端在 `ModelTree.cs`（TreeBuilder、UnitScale）、`SetReader.cs`。
- `meshes.json`：`{format:"navis-mesh-v1", binFile, modelUnits, unitsToMeters, origin{x,y,z}, itemCount, items:[{i,o,v,t,c?}]}`（`c`＝顏色分段 `[[起始三角形,"#rrggbb",透明度]…]`，不同色不共用頂點）；`meshes.bin` 每物件：v×3 float32（相對 origin）＋ t×3 uint32 區域索引，小端序。物件內頂點依座標去重，三角形依 fragment 順序附加。單位公尺。
- 檢視器載入：選 `properties.json` 即可自動找同名前綴的網格檔；也可拖放資料夾或「匯入資料夾」。檢視器名稱「Navisworks Model Review/Revise」。

## 檢視器架構（viewer/index.html）
- 類別 `KINDS`：pipe 直管、fitting 管件、valve 閥門、cvalve 控制閥、svalve 安全閥、equipment、instrument 儀表、structure、generic、support、logical、port、volume、other。`classify()`：ShortCode 空時，安全閥（名稱 PSV/PRV/TSV/PSE＋數字，或描述含 Relief/Safety）→ 控制閥（描述含 Valve，或名稱位號以 V 結尾如 LV-）→ 儀表（描述 CTCITransmitter/Gauge/Cylinder/LGPart 或 ISA 位號）。`isValveKind()` 涵蓋 valve／cvalve／svalve。
- 無網格時用外框＋屬性擬合（圓柱、彎頭、三通、異徑管、閥門複合體、支撐型鋼…）；有網格時畫真實三角形（`buildMeshGeo`，opq／shell 兩組索引緩衝、id 緩衝拾取、螢幕導數法線、雙面）。顏色來自類別（匯出沒有材質色）。
- 保溫半透明（`findShell`，結果存 `m.shellMask`；Insulation Thickness 為 0 一律不透明）依序嘗試：支管座（`shellByOlet`，Sweepolet 等：經 Location 的支管軸上「整圈、半徑相同」的保溫圓柱，跳過通過軸的主管截面圓盤）→ 管中心線（`shellBySkeleton`：閥門用 Location＋流向軸、彎頭用圓弧或兩端保溫圓環；閥體／閥帽保持實心、小彎頭本體以外零件整個半透明）→ 離中心線距離（`shellByRadius`，直的或 90° 彎頭殼，逐三角形判斷，本體保持不透明）→ 連通區塊（最大區塊 ≥0.9 倍外框對角線）→ 三角形順序（內管先、保溫後，區塊最大／中間邊 ≈ 外徑＋2×保溫厚度 ±4%，彎頭、長直管）→ 零件比對（`shellByParts`，閥門＋致動器）；三通另外用 `teeBranchShell` 依匯出區塊補上支管保溫圓柱、把管外徑區塊改回不透明。最後 `insDiscShell` 把端面上的薄圓片（直徑 ≈ 相接管外徑＋2×保溫 ±1%、正反兩面相距 ≤2 mm，是相鄰直管保溫的截面，例如 1" 法蘭端面 Ø233）也標成保溫。已知辨識不出：Coupling、Blind Flange、1 吋彎頭／部分小閥。「保溫不透明度」滑桿（`insAlpha`，存 localStorage）。
- 截面（`clip`／`clipPlanes()`，存 localStorage `clipPlanes`）：近／遠截面 自動或固定距離（公尺），仿 Navisworks 剔除設定；滾輪縮放 `zoomBy` 拉近到 `zoomMinDist()` 後改成軸心往前走，可穿過物件；W/A/S/D 平移（`panKeys`／`panStep`，輸入框內不作用）。
- 自動置中（`fitView`，離群值裁切、`#fitAll` 全部顯示）、圓周分段、線框、光影、類別開關。
- **閥門調整面板**（`valveFrame/editXf/editPanel/wireEdit/applyEdit`）：Face to Face、管徑（吋，截面保持圓形）、整體位移；Face to Face 只動「本體零件」，閥桿／手輪／致動器剛性不動；套焊小閥門兩端與保溫錐連成一個部件時當「混合零件」（`p.mixed`，`bodyW` 依離管中心線距離給權重，靠管線的頂點沿流向拉長、本體範圍 `vf.core` 內不動）；描述含 SW／SOCKET 時 `swSocket` 找承插口內側端面 `vf.sock`（近中心線、半徑 ≤0.9×外徑的頂點中最靠端面的內側站位），`swMap` 讓承插口整段平移、只拉長 `vf.swCore`～`vf.sock` 之間；網格拆成連通「部件」（`meshParts`），可單獨改尺寸（圓柱＝高＋直徑、方塊＝X/Y/Z）與位移，選取部件高亮；流向軸由相鄰零件投票、再用網格本體圓柱軸向判斷，管中心線取 SP3D `Location`。調整只存在畫面。選取物件時在原點畫 XYZ 座標軸（紅綠藍）。
- **顏色／模型樹／集合**：`buildStructure`（scene.tree、scene.models、scene.sets；舊檔依 path 推出）、`vis(o)`＝類別開著且 `!o.hid`（`applyVisibility`：樹節點 off、來源檔 off、`manHid`、`isolate`；隱藏物件不進 GPU 緩衝，改動設 `geoDirty`）、`nwColor`（`objRGB/objAlpha/meshVColor`，網格多一組 `trn` 索引緩衝畫透明物件）、群組選取 `group`／`selectGroup`／`showGroup`（只顯示、隱藏、批次調整 `batchEdit`、統計）、`searchItems`、`boxSelect`、量距 `measure`／`surfacePoint`（射線對該物件三角形）。網格在背景載入（`meshLoading` 時只畫擬合形狀，`miniLoad` 進度框）。
- **匯出 DXF**（`exportDxf`／`DxfWriter`，6b 節）：R12 文字 DXF、Polyface（依連通區塊拆、頂點去重）、圖層 `NW-<類別>`／`NW-<類別>-INSUL`、每物件一個圖塊＋隱藏屬性（含 `NW_EDIT`）、幾何經 `meshVertex`／`editPts` 套用調整。轉實體用 `tools/nw-mesh2solid.lsp`（`NWSOLID`：讀 Polyface → entmake MESH → CONVTOSOLID → 放回圖塊；**不要用 MESHSMOOTH**，它的確認對話框在腳本裡會被取消）。**不直接寫 DWG：需要付費函式庫（ODA SDK／RealDWG）**。驗證用 Python `ezdxf`。
- **管件調整**（`pipeEditable/pipeSkel/teeSkel/elbowFromBox/pipeXf/pipeEditPanel`）：直管、彎頭、法蘭、盲法蘭、三通可改管徑（變徑三通另有支管徑）與位移；`o.edit.pipe=true`。依中心線（直線／圓弧／主管＋支管）徑向變換，管壁乘外徑比、保溫與法蘭外緣平移半徑差。更新方式：網格只用 `bufferSubData` 改該物件的頂點區段，擬合形狀則重建。
- **保溫厚度調整**（`insRow/insRadial/insHidden/meshInsV`，`o.edit.ins0/ins`）：管件與閥門面板都有；保溫殼頂點（`m.insV`，來自 `findShell`）離中心線 r ≥ 管外徑/2 時加厚度差、更內側依比例縮放；閥門在本體變換後套用。厚度 0 不畫保溫殼（`o.insHid` 變動時 `geoDirty` 重建）。其他有保溫的物件（`insEditable`，異徑管、Cap、Coupling、支管座、儀表）用 `o.edit.gen`：`genXf`＋`meshInsDir`（保溫殼頂點沿去掉軸向分量的平均法線移動），面板只有保溫厚度與位移；沒中心線的管件也用它。

## 測試方式（容器內）
- 外掛語法檢查：mono `mcs` ＋自寫 stub（無法執行 Navisworks）。
- 檢視器：Playwright Chromium，啟動參數 `--use-angle=swiftshader --enable-unsafe-swiftshader --ignore-gpu-blocklist`；為了在頁面外存取內部函式，建一份副本，在 `document.getElementById("reset").addEventListener("click", function () { fitView(); });` 那行後面插入 `window.__d={...}` 再測（不要提交這份副本）。
- 真實匯出資料由使用者上傳，不在 repo 內：新的工作階段需要請使用者重新提供（`*.properties.json`、`*.meshes.json`、`*.meshes.bin`、`*.summary.csv`）。曾用的範例：LNG-10101、LNG-12514、完整廠區匯出（3351 物件，3160 有網格，1.3M 三角形）。

## 進度（已合併的 PR 重點）
網格匯出選項（#11）、WebGL2 檢視器（#12）、離群值自動置中（#13）、檢視器讀網格＋favicon（#14）、update.bat（#15、#17、#20、#21）、保溫半透明（#16）、載入體驗／資料夾選擇（#18）、輸出檔名後綴（#19）、彎頭／長直管保溫辨識（#22、#23）、閥門調整（#24、#29）、控制閥／儀表／安全閥類別（#25–#27）、保溫不透明度滑桿（#28）。**#30（部件編輯、英制管徑、座標軸、控制閥保溫殼）待使用者合併。** 2026-12：顏色、模型樹、來源檔、選集（外掛 formatVersion 2＋檢視器）。

## 待辦與已知問題
- 在公司電腦確認 Navisworks 程序名稱 `Roamer.exe`、外掛重裝流程、實機瀏覽器顯示。
- 保溫殼仍辨識不出的類別（見上）；網格沒有材質色；少數彎頭（4 個小彎頭未連接）、CType 尺寸為估算。
- 閥門調整：相鄰管件不跟著動；部件只有「保溫殼／圓柱／方塊」名稱，未自動標手輪；沒網格時沒有部件清單；調整未匯出成檔案。
- 可做的方向：改 Face to Face 時讓相鄰管件跟著延伸／縮短、把調整結果匯出 JSON、儀表擬合形狀。
