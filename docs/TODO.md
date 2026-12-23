# TODO

本檔只記專案「目前」的待辦、已知問題與想法，不記歷史（歷史用 `git log` 查）。待辦標記：【直接做】點名就能動手、【先討論】會改架構／輸出格式／引入新工具或方向未定、【使用者】需要使用者自己操作。維護規則寫在 `CLAUDE.md`。

## 目前狀態
- 外掛（屬性＋選用網格匯出，formatVersion 2：顏色、模型樹、來源檔、選集）與離線檢視器 `viewer/index.html` 都已合併到 `main`；開著的 PR 用 `gh` 查。
- 檢視器功能：網格／擬合形狀顯示、保溫半透明、閥門與管件調整（管徑、Face to Face、保溫厚度）、選集樹（左側整欄）／群組批次調整（搜尋 `#secSets` 與集合清單 `#setsBox` 依使用者要求先隱藏，拿掉 `hidden` 即恢復）、框選、量距、上方分頁工具列（檔案／常用／顯示，分組可依使用者回饋再調整；左右面板在「常用」切換顯示）、亮／暗主題、匯出 DXF（3D 網格；2D 上視／立面雙線＋中心線）、支撐圖初版（A3 三視圖＋45° 立體圖＋主要尺寸，可列印、下載 DXF）。
- 外掛支援 Manage／Simulate 2021、2022、2023（每版一份 DLL）；2021、2022 只試過編譯，還沒實機執行。
- 說明文件：`README.md`／`README.zh-TW.md`（英中一致的功能概覽，英文為 GitHub 首頁）、`docs/manual.zh-TW.md`（繁中完整手冊）。
- formatVersion 2 外掛、網格匯出加速、DXF＋`NWSOLID` 都還沒在實機驗證；下一步是取得使用者實機回報（待辦 1～5），再依結果修正。

## 待辦
1. 【使用者】實機匯出 formatVersion 2：確認 `ModelItem.HasModel/Model`、`Model.SourceFileName/Units`、`SelectionSets.RootItem`、`Search.FindAll(doc,false)`、`ModelGeometry.ActiveColor/OriginalColor` 正常、樹沒有重複中間層、大模型搜尋集耗時；把新的 `*.properties.json`／`*.meshes.*` 上傳，供容器內用真實 v2 資料測檢視器（2026-12-22 的 CPC3LNG_REGAS_20251205 只有 properties 與 bin，保溫殼辨識正常；還缺 `*.meshes.json` 才能驗證顏色分段）。
2. 【使用者】網格匯出耗時：同一批物件用改版前後的外掛各匯出一次，回報結果對話框的「其中網格 N 秒」與 meshes.bin 大小。
3. 【使用者】在公司電腦確認：Navisworks 程序名稱是否為 `Roamer.exe`（`update.bat`）、`build.bat install` 的 bundle 能被 Manage 2023 載入、Add-ins 頁籤按鈕位置、外掛 ID `NPEX`（`src/ExportPlugin.cs`）不與其他外掛衝突。
4. 【使用者】多版本外掛：把 2021、2022 的三個 API DLL 放進 `api\2021`、`api\2022`，執行 `build.bat package`，確認 `dist` 產生 ZIP，再到裝 2021、2022、2023 的電腦各試裝一次（按鈕出現、能匯出屬性與網格）。
5. 【使用者】AutoCAD 實機：開檢視器匯出的 DXF、執行 `tools/nw-mesh2solid.lsp` 的 `NWSOLID`，回報轉實體成功比例；整廠 DXF（估計約 120 MB）的瀏覽器記憶體與開檔時間；開「匯出 2D DXF」的上視圖／立面，確認雙線、中心線線型比例（`$LTSCALE` 10）是否合用；支撐圖的 DXF 已確認能開、能列印、中文正常（121C、123C；若再出現開檔全黑，原因尚未查明），再確認拉動尺寸後數字正確、列印比例（預設 1:圖面比例）與線寬合用。
6. 【使用者】驗證外掛細節：`DoubleLength`／`DoubleAngle` 的 `ToDouble()` 單位（模型單位、弧度）；同時選父子節點並勾「含子物件」是否重複（`ItemCollector.cs` 以 `HashSet<ModelItem>` 去重）；數萬物件的效能與取消。
7. 【直接做】保溫殼辨識補 Coupling、Blind Flange、1 吋彎頭、部分小閥門：在 `findShell` 的方法鏈（`shellBySkeleton`／`shellByRadius`…）加判斷；用 LNG-12514 測試資料（見專案記憶 test-data）以 Playwright 檢查 `m.shellMask`，且不可讓已辨識的物件退步。
8. 【直接做】擬合形狀的三通主管軸選錯（支管藏在保溫裡，如 LNG-12514 16"×8" 變徑三通）：`fitTee` 改用 `teeSkel` 的做法（另兩邊 ≈ 外徑＋2×保溫的軸當主管、Location 當中心）；驗證擬合端點與相鄰直管端點誤差 < 1e-5 m。
9. 【直接做】45° 彎頭加 1.5D／2.0D 選項：`pipeEditPanel`／`pipeXf`，比照 90° 彎頭保持 D 數（以名義管徑計）、交點固定；用 LNG-12514 的 45° 彎頭量兩端面位置驗證。
10. 【直接做】部件清單自動標手輪（`meshParts`／`partName`）：閥桿頂端、垂直流向軸的薄圓環判為手輪；在閥門調整面板確認名稱。
11. 【先討論】把檢視器調整（`o.edit`）與自建集合存成 JSON、可再載入：會新增檔案格式，需先定欄位。
12. 【先討論】2D DXF 下一步：隱藏線消除（依視線深度把被前方管段遮住的線切斷或改 HIDDEN 線型，`exportDxf2d`／`drawTube`）、三通主管雙線在支管開口斷開、Sweepolet 依 Location＋支管方向補中心線、是否加閥門符號；用 LNG-12514 以 ezdxf 讀回並出圖檢查。
13. 【先討論】改 Face to Face 時讓相鄰管件跟著延伸／縮短：需決定連接關係怎麼找、是否連鎖影響整條管線。
14. 【先討論】支撐圖下一步（`buildSheet`）：材料表（SP3D 的 `BOM description` 只有型鋼有規格＋切割長度，管夾、板件是空白，材質要另有來源，使用者還沒決定）、手動增減尺寸、圖框改成公司格式（需使用者提供範本）；先等使用者看過再定順序。

## 已知問題／限制
- 屬性中沒有旋轉或端點資訊，彎頭／三通／閥門方向由相鄰物件推算，推不出時畫外框方塊。
- 有網格時保溫殼辨識不出：Coupling、Blind Flange、1 吋彎頭與部分小閥門（維持不透明）。
- 無網格時：4 個小彎頭另一端沒有可接的零件、斜向異徑管退回方塊、型鋼斷面朝向（L 角落、C 開口）與斜撐對角線方向只能假設、CType 管托尺寸為估算、垂直管的管托仍是方塊。
- 半透明不排序（先寫深度再混色），只疊最前面一層；線段寬度固定 2 px；只支援 WebGL2。
- 調整：相鄰管件不跟著動；尺寸不依規格表自動變（法蘭盤外徑以平移近似）；1 吋承插彎頭擬合不出中心線只能移動；沒中心線的物件改保溫厚度結果不規則；沒有網格時沒有部件清單；調整只存在畫面。
- 巢狀 SP3D 節點的網格會在父子重複（只多檔案大小）。
- 外掛：進度視窗用 `DoEvents`，主視窗會短暫無回應；展開子物件階段沒有進度與取消；摘要「出現次數」會重複計同物件內的同名屬性。
- 2D DXF：不消除隱藏線；三通主管雙線穿過支管開口；閥門只畫本體雙線；斜向端面畫整個橢圓；推不出中心線的管件（Sweepolet、少數彎頭）略過。
- 支撐圖：斜切圓柱的交線等認不出的曲線維持小直線段；`Support Dry Weight` 為 0 時重量留白；上限 60000 個三角形。
- DXF：R12 只有 AutoCAD 色號；不封閉網格（多數保溫殼）轉不成實體；每個 Polyface 上限 32767 頂點，超過會切塊；相同形狀不共用圖塊。不直接寫 DWG（需 ODA SDK／RealDWG 付費原生函式庫）。
- S3D 端無法溝通，不期待額外屬性；`instanceGuid` 全為零，識別用 `SP3d Moniker`／`Object OID`。

## 想法
- 儀表擬合形狀；欄杆底板、爬梯護籠；格柵紋路。
- 外掛：依 ClassDisplayName 分組的摘要、屬性名稱過濾、超大量分檔或 NDJSON 輸出、直接輸出 DXF 並帶 Navisworks 顏色。
- DXF：圖層依 Pipeline／系統階層、保溫殼兩端補面以轉實體、相同形狀共用圖塊、依模型樹做巢狀圖塊。
- 框選改成外框相交；量距吸附端點／中心線。
