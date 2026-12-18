// 匯出主流程：逐物件讀取 → 串流寫入 properties.json → 累計摘要 → 寫 summary.csv。
// 先寫到 .tmp 暫存檔，全部成功才換成正式檔名；取消或失敗時刪除暫存檔，不留殘缺檔案。
// 完全沒有網路相關程式碼。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Autodesk.Navisworks.Api;

namespace NavisPropertyExport
{
    internal static class Exporter
    {
        // 輸出檔名＝使用者輸入的名稱 + 固定後綴，檢視器靠相同前綴自動配對屬性檔與網格檔
        public static string PropertiesFileName(string baseName) { return baseName + ".properties.json"; }
        public static string SummaryFileName(string baseName) { return baseName + ".summary.csv"; }
        public static string MeshIndexFileName(string baseName) { return baseName + ".meshes.json"; }
        public static string MeshBinFileName(string baseName) { return baseName + ".meshes.bin"; }

        /// <summary>從儲存視窗回傳的檔名取出前綴：去掉 .json 與多餘的 .properties 後綴；空白時用 export。</summary>
        public static string BaseNameFrom(string fileName)
        {
            string name = System.IO.Path.GetFileName(fileName);
            if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 5);
            if (name.EndsWith(".properties", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 11);
            name = name.Trim();
            return name.Length == 0 ? "export" : name;
        }

        /// <summary>sets：要一起寫出成員清單的選集／搜尋集（可為 null）。</summary>
        public static ExportResult Export(Document doc, IList<ModelItem> items, ExportContext ctx, List<SetInfo> sets, ProgressForm progress)
        {
            Stopwatch clock = Stopwatch.StartNew();
            ExportResult result = new ExportResult();
            result.JsonPath = System.IO.Path.Combine(ctx.Directory, PropertiesFileName(ctx.BaseName));
            result.CsvPath = System.IO.Path.Combine(ctx.Directory, SummaryFileName(ctx.BaseName));
            result.ScannedCount = items.Count;

            string jsonTmp = result.JsonPath + ".tmp";
            string csvTmp = result.CsvPath + ".tmp";
            MeshWriter meshes = ctx.ExportMeshes ? new MeshWriter(ctx.Directory, ctx.BaseName) : null;

            ItemReader reader = new ItemReader();
            TreeBuilder tree = new TreeBuilder();
            reader.Tree = tree;
            double[] bmin = null, bmax = null;   // 所有匯出物件的外框（模型單位）
            ReadOptions readOptions = new ReadOptions();
            readOptions.OnlySp3dNodes = ctx.OnlySp3dNodes;
            readOptions.SkipBuiltInCategories = ctx.SkipBuiltInCategories;
            int written = 0;
            SummaryBuilder summary = new SummaryBuilder();

            try
            {
                using (System.IO.FileStream fs = new System.IO.FileStream(jsonTmp, System.IO.FileMode.Create, System.IO.FileAccess.Write))
                using (System.IO.StreamWriter sw = new System.IO.StreamWriter(fs, new UTF8Encoding(false), 65536))   // false = 不含 BOM
                {
                    JsonWriter j = new JsonWriter(sw);
                    j.BeginObject(false);

                    j.Name("meta");
                    j.BeginObject(false);
                    j.Property("formatVersion", 2);
                    j.Property("exportedAt", DateTimeOffset.Now.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
                    j.Property("sourceFile", ctx.SourceFile);
                    j.Property("modelUnits", ctx.ModelUnits);
                    // 模型單位 → 公尺；外框、網格座標都是模型單位，乘上這個數字就是公尺
                    if (ctx.UnitsToMeters > 0) j.Property("unitsToMeters", ctx.UnitsToMeters);
                    j.Property("scope", ctx.ScopeName);
                    j.Property("includeDescendants", ctx.IncludeDescendants);
                    j.Property("scannedCount", items.Count);
                    j.Property("onlySp3dNodes", ctx.OnlySp3dNodes);
                    j.Property("skipBuiltInCategories", ctx.SkipBuiltInCategories);
                    j.Property("meshesExported", ctx.ExportMeshes);
                    if (ctx.ExportMeshes)
                    {
                        j.Property("meshIndexFile", MeshIndexFileName(ctx.BaseName));
                        j.Property("meshBinFile", MeshBinFileName(ctx.BaseName));
                    }
                    j.EndObject();

                    j.Name("items");
                    j.BeginArray(false);

                    int lastTick = Environment.TickCount;
                    progress.ReportProgress(0, items.Count);

                    for (int i = 0; i < items.Count; i++)
                    {
                        // index 是「實際寫出」的順序，被篩掉的節點不佔編號
                        ItemRecord rec = reader.Read(items[i], written, readOptions);
                        if (rec != null)
                        {
                            ItemJson.Write(j, rec);
                            summary.Add(rec);
                            if (rec.HasBoundingBox)
                            {
                                if (bmin == null) { bmin = (double[])rec.BoxMin.Clone(); bmax = (double[])rec.BoxMax.Clone(); }
                                for (int a = 0; a < 3; a++) { bmin[a] = Math.Min(bmin[a], rec.BoxMin[a]); bmax[a] = Math.Max(bmax[a], rec.BoxMax[a]); }
                            }
                            // 網格以「實際寫出的 index」為鍵；只有 SP3D 節點但幾何在子節點時，連同子孫幾何一起取
                            if (meshes != null) meshes.AddItem(rec.Index, items[i], !ctx.IncludeDescendants || ctx.OnlySp3dNodes);
                            written++;
                        }

                        // 約每 100 ms 更新一次畫面並處理「取消」
                        int now = Environment.TickCount;
                        if (now - lastTick > 100 || i == items.Count - 1)
                        {
                            lastTick = now;
                            progress.ReportProgress(i + 1, items.Count);
                        }
                        if (progress.CancelRequested)
                        {
                            result.Cancelled = true;
                            break;
                        }
                    }

                    if (!result.Cancelled)
                    {
                        j.EndArray();
                        // 篩選後的實際筆數要寫完才知道，所以放在 items 之後
                        j.Property("itemCount", written);

                        // 整體外框（模型單位）：檢視器可先用它畫出範圍、決定視角
                        j.Name("bounds");
                        if (bmin != null)
                        {
                            j.BeginObject(true);
                            j.Name("min"); j.WritePoint(bmin);
                            j.Name("max"); j.WritePoint(bmax);
                            j.EndObject();
                        }
                        else j.Null();

                        // 模型樹（匯出物件與所有上層節點）與來源檔
                        progress.SetMessage("寫入模型樹…");
                        tree.Write(j);

                        // 選集／搜尋集：成員對到匯出物件的 index
                        if (sets != null && sets.Count > 0)
                        {
                            List<SetRecord> recs = new List<SetRecord>();
                            for (int si = 0; si < sets.Count; si++)
                            {
                                progress.SetMessage("讀取選集 " + (si + 1) + " / " + sets.Count + "：" + sets[si].Label);
                                recs.Add(SetReader.Resolve(doc, sets[si], tree));
                            }
                            SetReader.Write(j, recs);
                            result.SetCount = recs.Count;
                        }
                        j.EndObject();
                        sw.Write('\n');
                    }
                }

                if (!result.Cancelled)
                {
                    progress.SetMessage("寫入 summary.csv…");
                    CsvWriter.Write(csvTmp, summary.Entries);

                    // 兩個暫存檔都成功後才覆蓋正式檔
                    Replace(jsonTmp, result.JsonPath);
                    Replace(csvTmp, result.CsvPath);
                    if (meshes != null)
                    {
                        progress.SetMessage("寫入 meshes.json…");
                        meshes.Finish(ctx);
                    }
                }
            }
            finally
            {
                if (meshes != null) meshes.Dispose();
                TryDelete(jsonTmp);
                TryDelete(csvTmp);
            }

            if (meshes != null && !result.Cancelled)
            {
                result.MeshItemCount = meshes.MeshItemCount;
                result.MeshFailedCount = meshes.FailedCount;
                result.MeshTriangleCount = meshes.TotalTriangles;
                result.MeshSeconds = meshes.Seconds;
                result.MeshBinPath = meshes.BinPath;
                result.MeshJsonPath = meshes.JsonPath;
            }
            result.ItemCount = written;
            result.CategoryCount = summary.CategoryCount;
            result.ErrorCount = reader.ErrorCount;
            result.ElapsedSeconds = clock.Elapsed.TotalSeconds;
            return result;
        }

        private static void Replace(string tmp, string dest)
        {
            if (System.IO.File.Exists(dest)) System.IO.File.Delete(dest);
            System.IO.File.Move(tmp, dest);
        }

        private static void TryDelete(string path)
        {
            try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
            catch (Exception) { /* 刪不掉就算了 */ }
        }
    }
}
