// 外掛進入點：Add-ins 頁籤的「匯出屬性」按鈕。
// 不可讓例外傳回 Navisworks：Execute() 最外層一定 try/catch。
// 不修改模型：全程只讀取 Selection / ModelItem / 屬性。
using System;
using System.Collections.Generic;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using WinForms = System.Windows.Forms;   // 別名：避免與 Autodesk.Navisworks.Api.Application 衝突

namespace NavisPropertyExport
{
    // 【不確定】Plugin 屬性的第二個參數是 4 個字元的開發者 ID，與第一個參數組成唯一識別。
    // 若與公司內其他外掛衝突，請改掉 "NPEX"。
    [Plugin("NavisPropertyExport", "NPEX",
        DisplayName = "匯出屬性",
        ToolTip = "把選取物件的所有屬性匯出成 .properties.json 與 .summary.csv")]
    // 【不確定】AddInLocation.AddIn：按鈕出現在 Add-ins 頁籤（通常在 External Tools 下拉選單內）。
    [AddInPlugin(AddInLocation.AddIn)]
    public class ExportPropertiesPlugin : AddInPlugin
    {
        private const string Title = "匯出屬性";
        private const int LargeCountThreshold = 5000;

        // 記住上次的輸出資料夾（僅存在於這次 Navisworks 執行期間）
        private static string _lastDirectory;

        public override int Execute(params string[] parameters)
        {
            try
            {
                return Run();
            }
            catch (Exception ex)
            {
                try
                {
                    WinForms.MessageBox.Show("匯出時發生錯誤：\n\n" + ex.Message + "\n\n" + ex.GetType().FullName,
                        Title, WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Error);
                }
                catch (Exception)
                {
                    // 連訊息視窗都失敗時，也不能讓例外傳回 Navisworks
                }
                return 0;
            }
        }

        private int Run()
        {
            Document doc = Autodesk.Navisworks.Api.Application.ActiveDocument;
            if (doc == null)
            {
                Info("目前沒有開啟的文件。");
                return 0;
            }

            // 取選取物件（立刻複製成 List，避免後續選取變動影響）
            List<ModelItem> selected = new List<ModelItem>();
            foreach (ModelItem m in doc.CurrentSelection.SelectedItems) selected.Add(m);
            List<SetInfo> sets = SetReader.List(doc);
            if (selected.Count == 0 && sets.Count == 0)
            {
                Info("請先在模型中選取要匯出的物件（或建立選集／搜尋集）。");
                return 0;
            }

            // 1) 選項
            bool includeDescendants;
            bool onlySp3d;
            bool skipBuiltIn;
            bool exportMeshes;
            bool exportSets;
            int scopeSet;
            string[] labels = new string[sets.Count];
            for (int i = 0; i < sets.Count; i++) labels[i] = sets[i].Label + (sets[i].IsSearch ? "（搜尋集）" : "");
            using (OptionsForm opt = new OptionsForm(selected.Count, labels))
            {
                if (opt.ShowDialog() != WinForms.DialogResult.OK) return 0;
                includeDescendants = opt.IncludeDescendants;
                onlySp3d = opt.OnlySp3dNodes;
                skipBuiltIn = opt.SkipBuiltInCategories;
                exportMeshes = opt.ExportMeshes;
                exportSets = opt.ExportSets;
                scopeSet = opt.ScopeSetIndex;
            }

            // 範圍來源是選集：改用選集的成員
            string scopeName = "selection";
            if (scopeSet >= 0)
            {
                using (new WaitCursor())
                {
                    selected = SetReader.Members(doc, sets[scopeSet]);
                }
                scopeName = sets[scopeSet].Label;
                if (selected.Count == 0)
                {
                    Info("選集「" + scopeName + "」沒有任何物件。");
                    return 0;
                }
            }

            // 2) 展開並去重
            List<ModelItem> items;
            using (new WaitCursor())
            {
                items = ItemCollector.Collect(selected, includeDescendants);
            }
            if (items.Count == 0)
            {
                Info("沒有可匯出的物件。");
                return 0;
            }

            // 3) 數量過多先確認（以展開後的數量為準）
            if (items.Count > LargeCountThreshold)
            {
                WinForms.DialogResult answer = WinForms.MessageBox.Show(
                    "將掃描 " + items.Count + " 個節點（超過 " + LargeCountThreshold + "），可能需要較長時間。\n\n是否繼續？",
                    Title, WinForms.MessageBoxButtons.YesNo, WinForms.MessageBoxIcon.Question);
                if (answer != WinForms.DialogResult.Yes) return 0;
            }

            // 4) 選輸出位置：檔名固定，只取資料夾
            string dir, baseName;
            if (!PickTarget(doc.FileName, exportMeshes, out dir, out baseName)) return 0;

            // 檔名固定，所以在這裡統一確認是否覆蓋（SaveFileDialog 只會檢查使用者輸入的檔名）
            List<string> names = new List<string>();
            names.Add(Exporter.PropertiesFileName(baseName));
            names.Add(Exporter.SummaryFileName(baseName));
            if (exportMeshes)
            {
                names.Add(Exporter.MeshIndexFileName(baseName));
                names.Add(Exporter.MeshBinFileName(baseName));
            }
            List<string> existing = new List<string>();
            foreach (string n in names)
                if (System.IO.File.Exists(System.IO.Path.Combine(dir, n))) existing.Add(n);
            if (existing.Count > 0)
            {
                WinForms.DialogResult ow = WinForms.MessageBox.Show(
                    "該資料夾已有以下檔案，是否覆蓋？\n\n" + string.Join("\n", existing.ToArray()),
                    Title, WinForms.MessageBoxButtons.YesNo, WinForms.MessageBoxIcon.Warning);
                if (ow != WinForms.DialogResult.Yes) return 0;
            }

            ExportContext ctx = new ExportContext();
            ctx.Directory = dir;
            ctx.BaseName = baseName;
            ctx.IncludeDescendants = includeDescendants;
            ctx.OnlySp3dNodes = onlySp3d;
            ctx.SkipBuiltInCategories = skipBuiltIn;
            ctx.ExportMeshes = exportMeshes;
            ctx.SourceFile = doc.FileName;
            ctx.ModelUnits = doc.Units.ToString();   // 【不確定】Document.Units 為 Units 列舉
            ctx.UnitsToMeters = UnitScale.ToMeters(ctx.ModelUnits);
            ctx.ScopeName = scopeName;
            ctx.ExportSets = exportSets;

            // 5) 匯出
            ExportResult result;
            using (ProgressForm progress = new ProgressForm())
            {
                progress.Show();
                try
                {
                    result = Exporter.Export(doc, items, ctx, exportSets ? sets : null, progress);
                }
                finally
                {
                    progress.Close();
                }
            }

            // 6) 結果訊息
            if (result.Cancelled)
            {
                Info("已取消，沒有輸出任何檔案。");
                return 0;
            }

            string msg = "匯出完成。\n\n"
                + "匯出物件數：" + result.ItemCount + "（掃描 " + result.ScannedCount + " 個節點）\n"
                + "屬性類別數：" + result.CategoryCount + "\n"
                + (result.SetCount > 0 ? "選集／搜尋集：" + result.SetCount + " 個\n" : "")
                + "耗時：" + result.ElapsedSeconds.ToString("0.0") + " 秒"
                + (exportMeshes ? "（其中網格 " + result.MeshSeconds.ToString("0.0") + " 秒）" : "") + "\n\n"
                + "檔案位置：\n" + result.JsonPath + "\n" + result.CsvPath;
            if (exportMeshes)
            {
                msg += "\n\n網格：" + result.MeshItemCount + " 個物件、" + result.MeshTriangleCount + " 個三角形\n"
                    + result.MeshBinPath + "\n" + result.MeshJsonPath;
                if (result.MeshFailedCount > 0) msg += "\n（有 " + result.MeshFailedCount + " 個物件取網格失敗，已略過）";
            }
            if (result.ErrorCount > 0)
            {
                msg += "\n\n注意：有 " + result.ErrorCount + " 個欄位讀取失敗，詳見屬性檔（.properties.json）內的 \"error\" 欄位。";
            }
            WinForms.MessageBox.Show(msg, Title, WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Information);
            return 0;
        }

        /// <summary>儲存視窗：使用者輸入的名稱當作檔名前綴，各輸出檔依固定後綴命名。</summary>
        private static bool PickTarget(string modelFile, bool withMeshes, out string dir, out string baseName)
        {
            dir = null; baseName = null;
            using (WinForms.SaveFileDialog dlg = new WinForms.SaveFileDialog())
            {
                dlg.Title = "輸入輸出名稱（會產生 名稱" + ".properties.json、名稱.summary.csv" + (withMeshes ? "、名稱.meshes.json、名稱.meshes.bin" : "") + "）";
                dlg.Filter = "輸出名稱（不需副檔名）|*.json";
                dlg.AddExtension = false;          // 顯示的就是輸入的名稱，不自動補副檔名
                dlg.OverwritePrompt = false;       // 覆蓋確認由 Run() 統一處理（檔名由前綴決定）
                string suggest = "export";
                try
                {
                    string m = System.IO.Path.GetFileNameWithoutExtension(modelFile);
                    if (!string.IsNullOrEmpty(m)) suggest = m;
                }
                catch (Exception) { }
                dlg.FileName = suggest;
                if (_lastDirectory != null && System.IO.Directory.Exists(_lastDirectory)) dlg.InitialDirectory = _lastDirectory;

                if (dlg.ShowDialog() != WinForms.DialogResult.OK) return false;

                string d = System.IO.Path.GetDirectoryName(dlg.FileName);
                if (string.IsNullOrEmpty(d)) return false;
                _lastDirectory = d;
                dir = d;
                baseName = Exporter.BaseNameFrom(dlg.FileName);
                return true;
            }
        }

        private static void Info(string text)
        {
            WinForms.MessageBox.Show(text, Title, WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Information);
        }

        /// <summary>簡單的等待游標（using 區塊內顯示沙漏）。</summary>
        private sealed class WaitCursor : IDisposable
        {
            private readonly WinForms.Cursor _old;
            public WaitCursor()
            {
                _old = WinForms.Cursor.Current;
                WinForms.Cursor.Current = WinForms.Cursors.WaitCursor;
            }
            public void Dispose()
            {
                WinForms.Cursor.Current = _old;
            }
        }
    }
}
