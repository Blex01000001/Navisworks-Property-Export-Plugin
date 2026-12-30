# 專案交接（給新的 Claude 工作階段／專案）

Navisworks Manage／Simulate 2021～2023 外掛「匯出屬性」＋離線網頁檢視器。用於 Smart 3D（SP3D）LNG 廠房模型：匯出選取物件的屬性（可選三角網格），再用單檔網頁 `viewer/index.html` 重建並顯示模型。Repo：Blex01000001/Navisworks-Property-Export-Plugin。

開始工作前先讀 `docs/TODO.md` 的「目前狀態」；使用者點名待辦時再讀該項。

## 與使用者合作的規則
- 一律用**繁體中文**回覆；**PR 標題／摘要／測試計畫用英文**（commit 見「Git 規則」）。
- 每次完成後用三段式回報：**改進／待處理的問題／建議**。
- 使用者睡覺或不在時，需求交給你全權做完，不要停下來問。
- 使用者只能在公司電腦實機驗證；你在容器內用無頭 Chromium（Playwright）測試，無法測 Navisworks。

## Git 規則
- 不直接在 `main` 上 commit；在開發分支工作。分支的 PR 合併後，新工作先從最新的 `main` 開新分支（前一個 PR 未合併時疊在它上面，PR base 指向該分支）。
- **commit 訊息用英文**，每完成一個獨立的修改就 commit。第一行簡述改了什麼，需要時空一行補充原因。結尾附 `Co-Authored-By` 與 `Claude-Session` 兩行；PR 內文結尾附 `Generated with Claude Code` 與 session 連結（見當次系統提示）。不要在任何推送的內容寫模型代號。
- 工作完成後 push 並開 PR，**只開 PR，不要合併**（除非使用者要求）；合併通常由使用者自己做，合併後才算完成。
- 需要了解過去的修改時，用 `git log`／`git log -p -- <檔案>` 查，不要在文件裡記歷史。

## TODO 維護規則（`docs/TODO.md`）
- 每次 commit 時一併更新：做完的刪掉、新發現的加進去、不適用的刪掉或改寫，並更新「目前狀態」。
- 只記目前狀態，不寫完成紀錄或歷史（歷史看 `git log`）；每項一行為主，保持精簡，整份約 80 行內（超過時精簡或合併「想法」區）。
- 結構：開頭說明用途與標記 →「目前狀態」3～5 行（新 session 只讀這段就能接手）→「待辦」（有編號，標【直接做】／【先討論】／【使用者】，寫清楚做什麼、改哪些檔案或函式、限制、怎麼驗證）→「已知問題／限制」→「想法」。
- 使用者說「做待辦 N」時以這份檔案的編號為準；整理時可重新編號。不要放在 `.claude/` 底下。

## CLAUDE.md 自身的維護
- 每個 session 都會整份載入，只放每次工作都用得到的內容，目標 150 行內；超過時把只有特定任務才用得到的內容移到 `docs/`，這裡留一行指引（寫一般路徑，不要用 `@路徑` 引用）。
- 同一件事只寫在一個地方，其他地方用路徑指過去。發現內容和程式不一致時，以程式為準並順手修正文件。

## Repo 結構
- `src/*.cs`：外掛（C# 5、csc v4.0.30319、**不用 NuGet**）。`ExportPlugin.cs`（命令、選檔、覆寫確認）、`Exporter.cs`（檔名 `名稱.properties.json／.summary.csv／.meshes.json／.meshes.bin`）、`MeshExporter.cs`（COM API：`ComApiBridge.ToInwOaPath` → `Fragments()` → `GenerateSimplePrimitives`）、`Forms.cs`、`Models.cs`、`ItemCollector/ItemReader/JsonWriter/CsvWriter/SummaryBuilder.cs`。
- `build.bat`（每版各編一份 DLL：2021＝v18、2022＝v19、2023＝v20，API DLL 取自 `api\<年份>\` 或安裝資料夾；`install` 安裝到 bundle、`package` 產生給同事的 ZIP；兩者與 `PackageContents.xml` 的版本要一致）、`bundle/PackageContents.xml`、`meshtest/`（COM 網格 API 小實驗）、`tools/dump-api.ps1`。
- `update.bat`：雙擊更新（git pull --ff-only main；原始碼變更才重裝外掛；Navisworks（`Roamer.exe`，待確認）執行中則跳過；最後開啟檢視器）。`.gitattributes` 設 `*.bat eol=crlf`。**bat 內不要在括號區塊的 echo 放未跳脫的 `)`**，用 goto 標籤。
- `viewer/index.html`：單檔、純 WebGL2、離線。`docs/manual.zh-TW.md`：繁中完整使用手冊（改功能時一起更新）；`README.md`（英文、GitHub 首頁）與 `README.zh-TW.md`（中文）是內容一致的功能概覽（新增或移除主要功能時兩份同步）。`docs/TODO.md`：目前狀態、待辦、已知問題、想法（每次 commit 時同步更新）。

## 匯出格式
- `properties.json`：`meta`（含 `meshIndexFile/meshBinFile/meshesExported`；v2 起 `formatVersion:2`、`unitsToMeters`、`scope`）、`items[]`（path、displayName、boundingBox、categories…；v2 起 `node`、`model`、`guid`、`color`＝#rrggbb、`transparency`）。v2 在 items 之後另有 `bounds`、`models[]`（來源檔）、`tree[]`（`{id,p,name,cls,item,model,hidden}`，父節點在前）、`selectionSets[]`（`{name,folder,type,items:[index]}`）。外掛端在 `ModelTree.cs`（TreeBuilder、UnitScale）、`SetReader.cs`。
- `meshes.json`：`{format:"navis-mesh-v1", binFile, modelUnits, unitsToMeters, origin{x,y,z}, itemCount, items:[{i,o,v,t,c?}]}`（`c`＝顏色分段 `[[起始三角形,"#rrggbb",透明度]…]`，不同色不共用頂點）；`meshes.bin` 每物件：v×3 float32（相對 origin）＋ t×3 uint32 區域索引，小端序。物件內頂點依座標去重，三角形依 fragment 順序附加。單位公尺。
- 檢視器載入：選 `properties.json` 即可自動找同名前綴的網格檔；也可拖放資料夾或「匯入資料夾」。檢視器名稱「Navisworks Model Review/Revise」。

## 檢視器架構（viewer/index.html）
- 類別 `KINDS`：pipe 直管、fitting 管件、valve 閥門、cvalve 控制閥、svalve 安全閥、equipment、instrument 儀表、structure、generic、support、logical、port、volume、other。`classify()`：ShortCode 空時，安全閥（名稱 PSV/PRV/TSV/PSE＋數字，或描述含 Relief/Safety）→ 控制閥（描述含 Valve，或名稱位號以 V 結尾如 LV-）→ 儀表（描述 CTCITransmitter/Gauge/Cylinder/LGPart 或 ISA 位號）。`isValveKind()` 涵蓋 valve／cvalve／svalve。
- 無網格時用外框＋屬性擬合（圓柱、彎頭、三通、異徑管、閥門複合體、支撐型鋼…）；有網格時畫真實三角形（`buildMeshGeo`，opq／shell 兩組索引緩衝、id 緩衝拾取、螢幕導數法線、雙面）。顏色預設依類別，「原色」切換成匯出的 Navisworks 顏色（`nwColor`，見下）。
- 保溫半透明（`findShell`，結果存 `m.shellMask`；Insulation Thickness 為 0 一律不透明）：網格有顏色分段時直接取灰色半透明的分段（`segShell`），沒有時才從形狀推測，依序嘗試：支管座（`shellByOlet`，Sweepolet 等：經 Location 的支管軸上「整圈、半徑相同」的保溫圓柱，跳過通過軸的主管截面圓盤）→ 管中心線（`shellBySkeleton`：閥門用 Location＋流向軸、彎頭用圓弧或兩端保溫圓環；閥體／閥帽保持實心、小彎頭本體以外零件整個半透明）→ 離中心線距離（`shellByRadius`，直的或 90° 彎頭殼，逐三角形判斷，本體保持不透明；直管的殼可能分段而比內管短，截面 < 外徑＋保溫厚度的圓柱視為內管；法蘭盤段＋頸部段整個算保溫）→ 連通區塊（最大區塊 ≥0.9 倍外框對角線）→ 三角形順序（內管先、保溫後，區塊最大／中間邊 ≈ 外徑＋2×保溫厚度 ±4%，彎頭、長直管）→ 零件比對（`shellByParts`，閥門＋致動器）；三通另外用 `teeBranchShell` 依匯出區塊補上支管保溫圓柱、把管外徑區塊改回不透明。最後 `insDiscShell` 把端面上的薄圓片（直徑 ≈ 相接管外徑＋2×保溫 ±1%、正反兩面相距 ≤2 mm，是相鄰直管保溫的截面，例如 1" 法蘭端面 Ø233）也標成保溫。形狀推測已知辨識不出：Coupling、Blind Flange、1 吋彎頭／部分小閥。「保溫不透明度」滑桿（`insAlpha`，存 localStorage）。
- 操作維修空間（`maintMask(o)`，結果存 `m.maint`）：同一物件網格裡「紅色＋半透明」的顏色分段（實際 `#8d0000`、0.5；保溫是灰色 `#8d8d8d`）。3D 照畫，**所有圖面都不畫**：`sheetMesh` 一律去掉，圖面要用外框時用 `drawnBox(o)`，不要直接用 `o.bmin/bmax`。
- 截面（`clip`／`clipPlanes()`，存 localStorage `clipPlanes`）：近／遠截面 自動或固定距離（公尺），仿 Navisworks 剔除設定；滾輪縮放 `zoomBy` 拉近到 `zoomMinDist()` 後改成軸心往前走，可穿過物件；W/A/S/D 平移（`panKeys`／`panStep`，輸入框內不作用）。
- 自動置中（`fitView`，離群值裁切、`#fitAll` 全部顯示）、圓周分段、線框、光影、類別開關。
- **版面**：上方分頁工具列 `#ribbon`（`.tabs` 分頁按鈕 ↔ `.page` 功能頁，頁內由 `.grp` 群組組成；`showTab`／`setRibbon` 收合）：檔案（匯入、匯出）／常用（視角、旋轉軸心、選取方式下拉 `#selBtn`（`setSelMode`／`selBox`）、量距、線框、保溫層、原色、左右面板切換 `#treeOn`／`#infoOn`）／顯示（類別、外觀、截面、來源檔下拉 `#modelsPanel`，用 `setupPopup`、亮暗主題 `#theme`：`<html data-theme>`，沒設＝跟隨系統；顏色一律用 CSS 變數）／Info（出圖：Nozzle & Platform、支撐圖）／平面圖（管線平面圖與 Volume 總表的全部設定）。新功能放進對應群組，不要放回左側欄；左側欄只有選集樹 `#tree`；警告在 `#meshStat`（3D 畫面上方）。
- **閥門調整面板**（`valveFrame/editXf/editPanel/wireEdit/applyEdit`）：Face to Face、管徑（吋，截面保持圓形）、整體位移；Face to Face 只動「本體零件」，閥桿／手輪／致動器剛性不動；套焊小閥門兩端與保溫錐連成一個部件時當「混合零件」（`p.mixed`，`bodyW` 依離管中心線距離給權重，靠管線的頂點沿流向拉長、本體範圍 `vf.core` 內不動）；描述含 SW／SOCKET 時 `swSocket` 找承插口內側端面 `vf.sock`（近中心線、半徑 ≤0.9×外徑的頂點中最靠端面的內側站位），`swMap` 讓承插口整段平移、只拉長 `vf.swCore`～`vf.sock` 之間；網格拆成連通「部件」（`meshParts`），可單獨改尺寸（圓柱＝高＋直徑、方塊＝X/Y/Z）與位移，選取部件高亮；流向軸由相鄰零件投票、再用網格本體圓柱軸向判斷，管中心線取 SP3D `Location`。調整只存在畫面。選取物件時在原點畫 XYZ 座標軸（紅綠藍）。
- **顏色／選集樹／集合**：`buildStructure`（scene.tree、scene.models、scene.sets；舊檔依 path 推出）、`vis(o)`＝類別開著且 `!o.hid`（`applyVisibility`：樹節點 off、來源檔 off、`manHid`、`isolate`；隱藏物件不進 GPU 緩衝，改動設 `geoDirty`）、`nwColor`（`objRGB/objAlpha/meshVColor`，網格多一組 `trn` 索引緩衝畫透明物件）、群組選取 `group`／`selectGroup`／`showGroup`（只顯示、隱藏、批次調整 `batchEdit`、統計）、多選 `toggleSelection`／`setSelection`（Ctrl＋點選，選集樹 Shift 連選 `treeRange`；兩個以上就是 `group`，`key:"multi"`）、`searchItems`、`boxSelect`、量距 `measure`／`surfacePoint`（射線對該物件三角形）。網格在背景載入（`meshLoading` 時只畫擬合形狀，`miniLoad` 進度框）。
- **匯出 DXF**（`exportDxf`／`DxfWriter`，6b 節）：R12 文字 DXF、Polyface（依連通區塊拆、頂點去重）、圖層 `NW-<類別>`／`NW-<類別>-INSUL`、每物件一個圖塊＋隱藏屬性（含 `NW_EDIT`）、幾何經 `meshVertex`／`editPts` 套用調整。轉實體用 `tools/nw-mesh2solid.lsp`（`NWSOLID`：讀 Polyface → entmake MESH → CONVTOSOLID → 放回圖塊；**不要用 MESHSMOOTH**，它的確認對話框在腳本裡會被取消）。**不直接寫 DWG：需要付費函式庫（ODA SDK／RealDWG）**。驗證用 Python `ezdxf`。
- **匯出 2D DXF**（`exportDxf2d`／`tubes2d`／`VIEWS_2D`，6c 節）：上視圖／四向立面／目前視角的正投影，只畫雙線＋中心線（`-CL` 圖層 CENTER 線型）；管段＝中心線取樣點＋外徑半徑（`pipeSkel`／`teeSpans`／`flangeAxial`／`valveFrame`／異徑管 prim），雙線為投影中心線的 2D 偏移。
- **支撐圖**（`buildSheet`，6d 節；畫面 `#sheet`、`renderSheet`）：`sheetItems`（零件→整組支撐）→ `sheetMesh`（合併頂點、去掉 SP3D 正反重複的三角形）→ `sheetEdges`（轉折／輪廓）＋`sheetSeams`（零件貫穿交線）→ `sheetCurves`（多邊形邊還原成圓 `e.cv`、圓柱切線 `e.cyl`）→ `sheetProject`（解析式隱藏線）→ `sheetClean`（線段）／`sheetArcs`（弧）→ `sheetPen` 圖元清單（圖框、資訊欄用平面圖的 `planFrame`／`planTitle`，紙張 `SUP_S`；內容 `supTbOpt`＝共用的 `planTb`＋每組支撐的圖號圖名 `supTbs`；`#plTb` 只有一份，`setPane` 時移到 `#supPane`；管線資訊 `sheetPipes`／`sheetPipeRows` 由 `sheetRows` 畫在資訊欄上方；`sheetTitle` 只剩儲槽圖用）→ `sheetSvg`（單位 mm）或 `sheetDxf`（R2000、三視圖 1:1、可編輯 DIMENSION）；尺寸 `sheetDims`（依連通零件 `M.comps` 挑位置）／`sheetDimRow`。周圍物件：`supFrame`（Volume 座標系＝前視圖方向、預設範圍 `supExt`，調整記在 `items[0].shBox`）→ `supAround`（`sheetClip` 切六面，兩切面相交的稜線在 `M.lines`）→ 圖層 `adj`；`drawSupBox` 畫 Volume。`syncSheet` 由 `showInfo`／`showGroup` 呼叫。
- **Nozzle & Platform**（`buildTank`，6e 節；`sheetKind`＝support／tank 共用 `#sheet`）：`tankItems`（選取 → 槽體 `tankFit`＋周圍零件）→ `tankNozzles`（端面同心圓 `n.pipe`＝管外徑，由 `buildTank` 的 `rings` 當成圓邊投影；旋轉體 `tankRevolve`＋法蘭、一端接槽體；帶彎管的以 `tankRaw` 找法蘭；屬性取自 port）／`tankPlatforms` → 每個視圖 `sheetClip` 沿平面切開（切口封面 `M.cap` 只負責遮擋）＋`sheetCutEdges` → `fit` 排版（俯視圖與立面圖的格子，取放得下的最大比例）。A1 先在 1/1.4 的圖幅排版再用 `sheetZoom` 放大。方位角 0°＝+Y＋`off`、順時針；預設分界 `tankCutZ`／`tankCutD`。**臥式**（`v.ax` 有值，`tankLying` 認軸向）：`tankLocal` 把槽體轉成直立座標，Nozzle 辨識共用（方位角＝端視圖角度、`n.st`＝軸向位置、`n.fs`＝法蘭面、帶彎管的 `tankDisc`／`tankRoot`）；`tankSaddles` 鞍座、`tankDatum` 尺寸基準（`o.tkDat`）、`tankLie` 方位；圖面由 `buildTank` 內的 `hzCells`／`hzSize`／`hzDraw` 畫。**臥式＋直筒**（`v.side`）：`tankNozzles` 先把 Nozzle 歸到各筒（`n.body`，-1＝臥式筒身）再用 `tankNozzlesOn` 辨識，上直筒的俯視圖是 `dome` 視圖。
- **Info 頁設定欄**（`tk`、`#tankPane`）：`tankPick` 決定目前的槽、`tk.cache` 存切開與投影的結果、分界記在 `o.tkCut`；`drawTankBox` 畫半透明 Volume。兩種圖共用：`setPane` 開關設定欄（支撐圖＝`#supPane`，下面保留物件屬性），`shView` 切換並排／圖紙／模型（`#shView` 與 `#sheetOpt` 只有一份，移到目前的設定欄，平面圖的 `#sheetOpt` 放在預覽上方 `#plOpt`；`body.shOn/.shSheet/.shModel`；並排的分隔線 `#shSplit`，和總表上緣的 `#bmSplit` 都由 `splitter` 處理，CSS 變數 `--shX`、`--bmH`）；`supPick` 決定要畫的支撐。
- **管線平面圖**（`buildPlan`，6f 節；`sheetKind`＝plan、設定 `pl`；控制項在工具列 `#page-plan`＝`plPane`，柱位在按鈕下方的 `.plp` 面板，其他內容多的在右邊欄位 `#plSide`：`.plSec[data-side]`，`planSide(項目)`／`pl.side` 一次一項，「選圖」小地圖 `#plMapBox` 在屬性欄的範圍清單下面；`pl.mapG`＝顯示整個區域，`mapArea` 依標高段 `mapBands` 畫；`planTab` 切到這一頁就進入、`planGo`／`planOpen`，`[data-plan]` 沒開時 inert；`planBtn` 只切換預覽，關著＝`shMode` 為 model（`planOff`），`renderSheet` 只更新設定不算圖、記 `pl.stale`）：`planScene`（範圍內物件逐一 `planGeo` 取線並快取，跨界的 `sheetClip`；合成一份遮擋網格 `A.keep`，各圖層分批 `sheetProject` 共用 `M.occ`）→ `planPipes` 中心線 → `planColScan` 認柱子（`off`＝小柱或使用者去掉的，`planCols` 只取要用的；使用者指定 `pl.set.col` → 名稱如 `2_A` → 構件編號 C 開頭 → 形狀；`planGrp` 所屬建築、`planDisc` 專業分類，都取自 System Path）→ `planAxes` 柱線與柱號 → `callouts`（`buildPlan` 內，外側 PipeRun 標註，尺寸 `PLAN_CO`）→ `planPlacer`（1 mm 格點陣，圖內標註挑壓到最少的位置）；邊界座標 `corner`；引線端點 `planTips`＝看得到的外緣；儀控圓圈 `planInst`；保溫外緣 `planIns`（中心線偏移、接頭處合併，閥門用網格保溫殼；線型 `in`）。**整區分圖**：`pl.set.cut`（東西／南北／標高三組分界）→ `planGrid` 每格一張圖（id＝`"i,j,k"`、`planContent` 判斷有無內容、`planNumber` 編號、全區同一比例，個別張的手動比例是 `pl.set.sc`／`box.sc` → `c.scale`，預覽上方 `fillScale`）；`planOpt(格)` 帶相鄰與上下層圖號、索引圖底圖（`planSite` 取整個模型外廓，`planKey`／`planCompass` 畫；方位是使用者填的 `pl.set.dir` 平面圖、`pl.set.keyDir` 索引圖＝[廠北在圖紙上的方向, 真北, 風向]，`planRot` 把模型座標轉到圖紙方向，`buildPlan` 裡 `RW` 是模型座標、`R` 之後都是轉過的）給 `buildPlan`；圖框格線 `planFrame`、右下資訊欄 `planTitle`（手動內容 `planTb`，存 localStorage `planTitle`，有總表時也存進總表檔的 `titleBlock`，開檔 `bmTitle`；**repo 公開，公司名稱與 LOGO 不寫進程式**；LOGO 的 DXF 由 `logoDxf` 讀成 `{w,h,e}`，`logoSvg` 畫、`sheetDxf` 寫成圖塊）；自動分圖 `planAuto`（開啟時依 `planBlds()[0]` 執行）→ `planSplit`／`planFloors`；指定張數 `pl.set.cnt` → `planCount`（`planEven`，換分界都走 `planRecut`）；自訂區域 `planFree`（`pl.set.free`）；長清單收折 `planFold`；`planShift` 在增刪分界時搬移個別設定；`planBatch` 全部 PDF（`#prAll`）／DXF（`zipStore`）。
- **Volume Index 圖面**（`buildIndex`，和平面圖共用預覽：`pl.ix`、`planShow` 互斥，按鈕 `#ixBtn`）：`ixOpt`（目前的區域 `mapQ`、設定 `bm.index[]`＝`{gids,no,own,title,sc}`，`ixAt`／`ixSet`，欄位 `#ixBox`）→ `ixSite` 整場底圖（`bmSite(…, true)`＋`a.cols`＋細線 `a.top`＝土木結構由上往下看得到的線，`ixTopo` 用 `sheetProject` 算、`ixAsk`／`ixPump` 背景排程、`ixFlush` 存檔前算完、`ixPack` 壓成字串存進總表；沒有網格時用 `ixLines` 的梁中心線 `a.det`）→ `ixTop` 只留由上往下看得到的 Volume → 紅框＋交叉線，圖號寫進白底橢圓（`forms` 一行／兩行／轉直 → `oval` 大小 → `spot` 位置；放不下時省略開頭或拉引線），底圖與紅線遇到橢圓用 `gaps` 斷開（所以不用填白）。
- **Volume 總表**（畫面用詞是 Volume，程式識別字與檔名仍是 box；`bm`，6g 節；`#bmPane`、工具列群組 `#plBm`、檔案 `.boxes.json`＝`navis-box-v1`、備份 localStorage `boxMaster`）：`bm.areas[]`＝一區的分圖設定 `set`（`BM_F`）＋`boxes[]`（`cell`＝`"i,j,k"`、固定圖號），座標不存，由 `planCells` 算；`pl.area`＝目前正在編輯的區，`planGrid` 先 `bmPull`（設定→總表）再 `bmFill`（圖號以總表為準）；`bmFind`／`bmGrp` 認出同一棟（`planGrp`）；畫面上這一層叫「**範圍**」（程式裡是 area），再上一層「**區域**」是 `bm.groups`（`area.gid`）：規則 `bmFmt`／`bmTitleG`、流水序號 `box.k`、`bmAssignG` 編號、`bmMan` 手動、`bmMove` 換區域、`bmPages` 第幾張、`bmRuleFill` 規則欄；`bmTree` 範圍清單、`bmDelArea`／`bmOnOff` 刪除、`bmHist`／`bmMark`／`bmUndo` 復原（`bmStore` 時記一步）、`bmSplit`／`bmMates` 拆開與合併；`bmNear` 相鄰（`bmAdj` 給 `buildPlan` 的 `opt.adj` 分段）、`bmCheck` 問題、`bmDrag`／`bmLinks` 吸附與共用面、`bmDraw` 3D、`bmScene` 沒有模型時的場景（`scene.meta.bm`）、`bmTable`／`bmCsv`。全廠 KEY PLAN：`bmBase` 存每區的 `cols`／`out`／`eq` → `bmOut` 切在範圍內 → `bmSite`（`planUnion` 合併外廓，格式同 `planSite`）。
- **管件調整**（`pipeEditable/pipeSkel/teeSkel/elbowFromBox/pipeXf/pipeEditPanel`）：直管、彎頭、法蘭、盲法蘭、三通可改管徑（變徑三通另有支管徑）與位移；`o.edit.pipe=true`。依中心線（直線／圓弧／主管＋支管）徑向變換，管壁乘外徑比、保溫與法蘭外緣平移半徑差。更新方式：網格只用 `bufferSubData` 改該物件的頂點區段，擬合形狀則重建。
- **保溫厚度調整**（`insRow/insRadial/insHidden/meshInsV`，`o.edit.ins0/ins`）：管件與閥門面板都有；保溫殼頂點（`m.insV`，來自 `findShell`）離中心線 r ≥ 管外徑/2 時加厚度差、更內側依比例縮放；閥門在本體變換後套用。厚度 0 不畫保溫殼（`o.insHid` 變動時 `geoDirty` 重建）。其他有保溫的物件（`insEditable`，異徑管、Cap、Coupling、支管座、儀表）用 `o.edit.gen`：`genXf`＋`meshInsDir`（保溫殼頂點沿去掉軸向分量的平均法線移動），面板只有保溫厚度與位移；沒中心線的管件也用它。

## 測試方式（容器內）
- 外掛語法檢查：mono `mcs` ＋自寫 stub（無法執行 Navisworks）。
- 檢視器：Playwright Chromium，啟動參數 `--use-angle=swiftshader --enable-unsafe-swiftshader --ignore-gpu-blocklist`；為了在頁面外存取內部函式，建一份副本，在 `document.getElementById("reset").addEventListener("click", function () { fitView(); });` 那行後面插入 `window.__d={...}` 再測（不要提交這份副本）。
- 真實匯出資料由使用者上傳，不在 repo 內：新的工作階段需要請使用者重新提供（`*.properties.json`、`*.meshes.json`、`*.meshes.bin`、`*.summary.csv`）。曾用的範例：LNG-10101、LNG-12514、完整廠區匯出（3351 物件，3160 有網格，1.3M 三角形）。
