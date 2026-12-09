// 網格匯出「最小測試版」：確認這台機器能不能用 COM API 取得選取物件的三角網格。
// 獨立於主外掛（另一個 DLL、另一個 bundle），出問題不會影響「匯出屬性」。
// 只讀取，不修改模型。每一步都會記錄成功／失敗，結果寫進 mesh-test.txt。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using ComBridge = Autodesk.Navisworks.Api.ComApi;           // ComApiBridge 在 Autodesk.Navisworks.ComApi.dll
using Com = Autodesk.Navisworks.Api.Interop.ComApi;         // InwOa* 型別在 Autodesk.Navisworks.Interop.ComApi.dll
using WinForms = System.Windows.Forms;

namespace NavisMeshTest
{
    [Plugin("NavisMeshTest", "NPMT",
        DisplayName = "網格測試",
        ToolTip = "測試能否取得選取物件的三角網格（輸出 mesh-test.txt 與 mesh-test.obj）")]
    [AddInPlugin(AddInLocation.AddIn)]
    public class MeshTestPlugin : AddInPlugin
    {
        private const string Title = "網格測試";
        private const int MaxItems = 10;            // 最多測試幾個有幾何的物件
        private const int MaxTrianglesPerItem = 200000;

        public override int Execute(params string[] parameters)
        {
            try { return Run(); }
            catch (Exception ex)
            {
                try
                {
                    WinForms.MessageBox.Show("發生錯誤：\n\n" + ex.Message + "\n\n" + ex.GetType().FullName + "\n\n" + ex.StackTrace,
                        Title, WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Error);
                }
                catch (Exception) { }
                return 0;
            }
        }

        private int Run()
        {
            Document doc = Autodesk.Navisworks.Api.Application.ActiveDocument;
            if (doc == null || doc.CurrentSelection.SelectedItems.Count == 0)
            {
                WinForms.MessageBox.Show("請先選取幾個物件（建議選 1～3 個，例如一支管托或一支管子）。", Title);
                return 0;
            }

            string dir;
            using (WinForms.FolderBrowserDialog dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "選擇輸出資料夾（會寫入 mesh-test.txt 與 mesh-test.obj）";
                if (dlg.ShowDialog() != WinForms.DialogResult.OK) return 0;
                dir = dlg.SelectedPath;
            }

            StringBuilder report = new StringBuilder();
            StringBuilder obj = new StringBuilder();
            report.AppendLine("網格測試報告  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine("模型單位：" + doc.Units);
            int vertexBase = 0, tested = 0, okItems = 0;

            foreach (ModelItem sel in doc.CurrentSelection.SelectedItems)
            {
                foreach (ModelItem item in sel.DescendantsAndSelf)
                {
                    if (!item.HasGeometry) continue;
                    if (tested >= MaxItems) break;
                    tested++;
                    if (TestItem(item, report, obj, ref vertexBase)) okItems++;
                }
                if (tested >= MaxItems) break;
            }

            report.AppendLine();
            report.AppendLine("共測試 " + tested + " 個有幾何的物件，成功取得網格 " + okItems + " 個。");

            string txtPath = Path.Combine(dir, "mesh-test.txt");
            string objPath = Path.Combine(dir, "mesh-test.obj");
            File.WriteAllText(txtPath, report.ToString(), new UTF8Encoding(true));
            File.WriteAllText(objPath, obj.ToString(), new UTF8Encoding(false));

            WinForms.MessageBox.Show("完成。成功 " + okItems + " / " + tested + "\n\n報告：" + txtPath + "\n網格：" + objPath +
                "\n\n請把 mesh-test.txt 傳給我（mesh-test.obj 若不大也可以）。", Title);
            return 0;
        }

        private static string D(double v) { return v.ToString("0.#####", CultureInfo.InvariantCulture); }

        private bool TestItem(ModelItem item, StringBuilder report, StringBuilder obj, ref int vertexBase)
        {
            report.AppendLine();
            report.AppendLine("=== " + item.DisplayName + "  (" + item.ClassDisplayName + ") ===");
            BoundingBox3D bb = item.BoundingBox();
            if (bb != null)
                report.AppendLine("ModelItem 外框：min(" + D(bb.Min.X) + ", " + D(bb.Min.Y) + ", " + D(bb.Min.Z) + ")  max(" + D(bb.Max.X) + ", " + D(bb.Max.Y) + ", " + D(bb.Max.Z) + ")");

            string step = "ToInwOaPath";
            try
            {
                Com.InwOaPath path = ComBridge.ComApiBridge.ToInwOaPath(item);
                step = "Fragments";
                // 不直接寫集合型別名稱（不同版本的 interop 名稱不同），轉成 IEnumerable 逐一取出
                List<object> frags = new List<object>();
                foreach (object fragObj in (System.Collections.IEnumerable)path.Fragments()) frags.Add(fragObj);
                report.AppendLine("Fragment 數：" + frags.Count);

                TriangleCollector all = new TriangleCollector();
                int fragNo = 0;
                foreach (object fo in frags)
                {
                    fragNo++;
                    step = "fragment " + fragNo + " 取得矩陣";
                    Com.InwOaFragment3 frag = (Com.InwOaFragment3)fo;
                    double[] m = ReadMatrix(frag);
                    step = "fragment " + fragNo + " GenerateSimplePrimitives";
                    TriangleCollector c = new TriangleCollector();
                    c.Limit = MaxTrianglesPerItem;
                    frag.GenerateSimplePrimitives(Com.nwEVertexProperty.eNORMAL, c);
                    report.AppendLine("  fragment " + fragNo + "：三角形 " + c.TriangleCount + "，頂點 " + c.Vertices.Count / 3 + "，矩陣=" + (m == null ? "無" : "有"));
                    all.Append(c, m);
                }

                if (all.TriangleCount == 0)
                {
                    report.AppendLine("→ 沒有取得任何三角形（可能只有線或點）。");
                    return false;
                }
                // 三種座標轉換各算一次外框，與 ModelItem 外框比較，看哪一種吻合
                string best = ReportVariants(all, bb, report);
                report.AppendLine("→ 最吻合的轉換：" + best);
                WriteObj(item.DisplayName, all, best, obj, ref vertexBase);
                return true;
            }
            catch (Exception ex)
            {
                report.AppendLine("→ 失敗於步驟「" + step + "」：" + ex.GetType().FullName + "：" + ex.Message);
                return false;
            }
        }

        // 局部座標 → 世界座標的矩陣（16 個數，COM 陣列從 1 起算）；取不到回傳 null
        private static double[] ReadMatrix(Com.InwOaFragment3 frag)
        {
            object t = frag.GetLocalToWorldMatrix();
            Com.InwLTransform3f3 tr = t as Com.InwLTransform3f3;
            if (tr == null) return null;
            Array a = (Array)(object)tr.Matrix;
            double[] m = new double[16];
            for (int i = 0; i < 16; i++) m[i] = Convert.ToDouble(a.GetValue(i + 1), CultureInfo.InvariantCulture);
            return m;
        }

        // 轉換方式：raw = 不轉換；colmajor = 平移在 13～15；rowmajor = 平移在 4、8、12
        private static void Transform(string mode, double[] m, double x, double y, double z, out double ox, out double oy, out double oz)
        {
            if (m == null || mode == "raw") { ox = x; oy = y; oz = z; return; }
            if (mode == "colmajor")
            {
                ox = m[0] * x + m[4] * y + m[8] * z + m[12];
                oy = m[1] * x + m[5] * y + m[9] * z + m[13];
                oz = m[2] * x + m[6] * y + m[10] * z + m[14];
            }
            else
            {
                ox = m[0] * x + m[1] * y + m[2] * z + m[3];
                oy = m[4] * x + m[5] * y + m[6] * z + m[7];
                oz = m[8] * x + m[9] * y + m[10] * z + m[11];
            }
        }

        private static string ReportVariants(TriangleCollector all, BoundingBox3D bb, StringBuilder report)
        {
            string[] modes = new string[] { "raw", "colmajor", "rowmajor" };
            string best = "raw"; double bestErr = double.MaxValue;
            foreach (string mode in modes)
            {
                double[] lo = new double[] { double.MaxValue, double.MaxValue, double.MaxValue };
                double[] hi = new double[] { double.MinValue, double.MinValue, double.MinValue };
                for (int i = 0; i < all.Vertices.Count; i += 3)
                {
                    double x, y, z;
                    Transform(mode, all.Matrices[i / 3], all.Vertices[i], all.Vertices[i + 1], all.Vertices[i + 2], out x, out y, out z);
                    double[] p = new double[] { x, y, z };
                    for (int k = 0; k < 3; k++) { if (p[k] < lo[k]) lo[k] = p[k]; if (p[k] > hi[k]) hi[k] = p[k]; }
                }
                double err = 0;
                if (bb != null)
                    err = Math.Abs(lo[0] - bb.Min.X) + Math.Abs(lo[1] - bb.Min.Y) + Math.Abs(lo[2] - bb.Min.Z)
                        + Math.Abs(hi[0] - bb.Max.X) + Math.Abs(hi[1] - bb.Max.Y) + Math.Abs(hi[2] - bb.Max.Z);
                report.AppendLine("  [" + mode + "] 外框 min(" + D(lo[0]) + ", " + D(lo[1]) + ", " + D(lo[2]) + ") max(" + D(hi[0]) + ", " + D(hi[1]) + ", " + D(hi[2]) + ")  與 ModelItem 外框誤差 " + D(err));
                if (err < bestErr) { bestErr = err; best = mode; }
            }
            return best;
        }

        private static void WriteObj(string name, TriangleCollector all, string mode, StringBuilder obj, ref int vertexBase)
        {
            obj.AppendLine("o " + name.Replace(' ', '_'));
            int n = all.Vertices.Count / 3;
            for (int i = 0; i < n; i++)
            {
                double x, y, z;
                Transform(mode, all.Matrices[i], all.Vertices[i * 3], all.Vertices[i * 3 + 1], all.Vertices[i * 3 + 2], out x, out y, out z);
                obj.AppendLine("v " + D(x) + " " + D(y) + " " + D(z));
            }
            for (int t = 0; t < n / 3; t++)
                obj.AppendLine("f " + (vertexBase + t * 3 + 1) + " " + (vertexBase + t * 3 + 2) + " " + (vertexBase + t * 3 + 3));
            vertexBase += n;
        }
    }

    // 收集 GenerateSimplePrimitives 回呼的三角形（每個三角形 3 個頂點，座標為該 fragment 的局部座標）
    public class TriangleCollector : Com.InwSimplePrimitivesCB
    {
        public List<double> Vertices = new List<double>();   // x,y,z 連續
        public List<double[]> Matrices = new List<double[]>();   // 每個頂點對應的矩陣（同一 fragment 共用）
        public int Limit = int.MaxValue;

        public int TriangleCount { get { return Vertices.Count / 9; } }

        public void Append(TriangleCollector other, double[] matrix)
        {
            Vertices.AddRange(other.Vertices);
            for (int i = 0; i < other.Vertices.Count / 3; i++) Matrices.Add(matrix);
        }

        private void Add(Com.InwSimpleVertex v)
        {
            Array c = (Array)(object)v.coord;
            Vertices.Add(Convert.ToDouble(c.GetValue(1), CultureInfo.InvariantCulture));
            Vertices.Add(Convert.ToDouble(c.GetValue(2), CultureInfo.InvariantCulture));
            Vertices.Add(Convert.ToDouble(c.GetValue(3), CultureInfo.InvariantCulture));
        }

        public void Triangle(Com.InwSimpleVertex v1, Com.InwSimpleVertex v2, Com.InwSimpleVertex v3)
        {
            if (TriangleCount >= Limit) return;
            Add(v1); Add(v2); Add(v3);
        }
        public void Line(Com.InwSimpleVertex v1, Com.InwSimpleVertex v2) { }
        public void Point(Com.InwSimpleVertex v1) { }
        public void SnapPoint(Com.InwSimpleVertex v1) { }
    }
}
