// 選用功能：把物件的三角網格寫成 meshes.bin（二進位）與 meshes.json（索引）。
// 做法已在實機驗證（見 meshtest/）：ComApiBridge.ToInwOaPath → Fragments → GenerateSimplePrimitives，
// 座標用 fragment 的 LocalToWorld 矩陣轉成世界座標（單位與 ModelItem 外框相同）。
// 只讀取，不修改模型。單一物件失敗只記錄，不中斷整個匯出。
// 注意：本專案相容 C# 5。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Autodesk.Navisworks.Api;
using ComBridge = Autodesk.Navisworks.Api.ComApi;           // ComApiBridge 在 Autodesk.Navisworks.ComApi.dll
using Com = Autodesk.Navisworks.Api.Interop.ComApi;         // InwOa* 型別在 Autodesk.Navisworks.Interop.ComApi.dll

namespace NavisPropertyExport
{
    /// <summary>
    /// 三角形回呼：頂點先做世界座標轉換，再以相同座標合併（共用頂點）。
    /// 每個三角形 Navisworks 都會經 COM 傳 3 個頂點物件進來，是匯出最耗時的地方，所以這裡盡量少配置、少轉型：
    /// 座標用 Array.Copy 一次複製（不逐一 GetValue 裝箱）、讀完立即釋放頂點的 COM 包裝、陣列重複使用。
    /// 任何加速做法失敗時自動改回原本的寫法（靜態旗標，之後的物件都用慢的但可靠的做法）。
    /// </summary>
    public sealed class MeshCollector : Com.InwSimplePrimitivesCB
    {
        private struct Key : IEquatable<Key>
        {
            public float X, Y, Z;
            public bool Equals(Key o) { return X == o.X && Y == o.Y && Z == o.Z; }
            public override bool Equals(object obj) { return obj is Key && Equals((Key)obj); }
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = X.GetHashCode();
                    h = h * 397 ^ Y.GetHashCode();
                    h = h * 397 ^ Z.GetHashCode();
                    return h;
                }
            }
        }

        // 加速做法的開關；第一次失敗就關掉，整個 Navisworks 工作階段內都用保守做法
        internal static bool FastCoord = true;        // Array.Copy 讀座標
        internal static bool ReleaseVertices = true;  // 讀完就 Marshal.ReleaseComObject 頂點

        private readonly Dictionary<Key, int> _map = new Dictionary<Key, int>();
        private readonly double[] _c = new double[3];
        public float[] Vertices = new float[3 * 4096];   // x,y,z 連續（已減去 origin），有效長度 VertexCount*3
        public int[] Indices = new int[3 * 8192];         // 每 3 個一個三角形，有效長度 TriangleCount*3
        private int _vn, _in;
        public double[] Matrix;                           // 目前 fragment 的矩陣（16 個數，column-major 排列）
        public double[] Origin = new double[3];
        public int MaxTriangles = 200000;
        public bool Truncated;

        public int TriangleCount { get { return _in / 3; } }
        public int VertexCount { get { return _vn / 3; } }
        public int FloatCount { get { return _vn; } }
        public int IndexCount { get { return _in; } }

        /// <summary>
        /// 開始另一種顏色的幾何：之後的頂點不和前面的共用（檢視器依頂點上色，共用頂點會讓交界的三角形顏色錯）。
        /// 同色的幾何仍共用頂點，保溫殼辨識用的連通性不變。
        /// </summary>
        public void BreakVertexSharing()
        {
            _map.Clear();
        }

        /// <summary>清空內容給下一個物件重複使用（保留已配置的陣列）。</summary>
        public void Reset()
        {
            _map.Clear();
            _vn = 0; _in = 0;
            Matrix = null;
            Truncated = false;
        }

        private void ReadCoord(Com.InwSimpleVertex v)
        {
            Array c = (Array)(object)v.coord;   // COM 陣列從 1 起算
            if (FastCoord)
            {
                try
                {
                    // 從陣列下界開始複製 3 個，float→double 自動放寬，不裝箱
                    Array.Copy(c, _c, 3);
                    return;
                }
                catch (Exception)
                {
                    FastCoord = false;
                }
            }
            _c[0] = Convert.ToDouble(c.GetValue(1), CultureInfo.InvariantCulture);
            _c[1] = Convert.ToDouble(c.GetValue(2), CultureInfo.InvariantCulture);
            _c[2] = Convert.ToDouble(c.GetValue(3), CultureInfo.InvariantCulture);
        }

        private int AddVertex(Com.InwSimpleVertex v)
        {
            ReadCoord(v);
            double x = _c[0], y = _c[1], z = _c[2];
            double[] m = Matrix;
            if (m != null)
            {
                double wx = m[0] * x + m[4] * y + m[8] * z + m[12];
                double wy = m[1] * x + m[5] * y + m[9] * z + m[13];
                double wz = m[2] * x + m[6] * y + m[10] * z + m[14];
                x = wx; y = wy; z = wz;
            }
            Key k = new Key();
            k.X = (float)(x - Origin[0]);
            k.Y = (float)(y - Origin[1]);
            k.Z = (float)(z - Origin[2]);
            int idx;
            if (!_map.TryGetValue(k, out idx))
            {
                idx = _vn / 3;
                _map[k] = idx;
                if (_vn + 3 > Vertices.Length) Array.Resize(ref Vertices, Vertices.Length * 2);
                Vertices[_vn++] = k.X; Vertices[_vn++] = k.Y; Vertices[_vn++] = k.Z;
            }
            return idx;
        }

        public void Triangle(Com.InwSimpleVertex v1, Com.InwSimpleVertex v2, Com.InwSimpleVertex v3)
        {
            if (TriangleCount >= MaxTriangles) { Truncated = true; Release(v1, v2, v3); return; }
            int a = AddVertex(v1), b = AddVertex(v2), c = AddVertex(v3);
            Release(v1, v2, v3);
            if (a == b || b == c || a == c) return;   // 退化三角形
            if (_in + 3 > Indices.Length) Array.Resize(ref Indices, Indices.Length * 2);
            Indices[_in++] = a; Indices[_in++] = b; Indices[_in++] = c;
        }

        // 每個三角形會產生 3 個 COM 包裝物件（RCW）；不立即釋放的話要等 GC 在主執行緒上慢慢清，
        // 幾百萬個三角形時會拖慢整個匯出。同一個物件只釋放一次。
        private static void Release(object a, object b, object c)
        {
            if (!ReleaseVertices) return;
            try
            {
                ReleaseOne(a);
                if (!ReferenceEquals(b, a)) ReleaseOne(b);
                if (!ReferenceEquals(c, a) && !ReferenceEquals(c, b)) ReleaseOne(c);
            }
            catch (Exception)
            {
                ReleaseVertices = false;
            }
        }

        private static void ReleaseOne(object o)
        {
            if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }

        public void Line(Com.InwSimpleVertex v1, Com.InwSimpleVertex v2) { Release(v1, v2, null); }
        public void Point(Com.InwSimpleVertex v1) { Release(v1, null, null); }
        public void SnapPoint(Com.InwSimpleVertex v1) { Release(v1, null, null); }
    }

    /// <summary>
    /// 串流寫出 meshes.bin：每個物件一段，依序為 float32 頂點（x,y,z）與 uint32 索引（該物件內的編號），小端序。
    /// 索引檔 meshes.json 記錄每段的位元組位置，在 Finish() 時才寫。
    /// </summary>
    internal sealed class MeshWriter : IDisposable
    {

        private sealed class Entry
        {
            public int Item; public long Offset; public int VertexCount; public int TriangleCount; public bool Truncated;
            /// <summary>顏色分段（只有物件內有不只一種顏色時才有）：起始三角形、#rrggbb、透明度。</summary>
            public List<int> SegStart; public List<string> SegColor; public List<double> SegTrans;
        }

        // 目前物件的顏色分段（CollectItem 填入）
        private readonly List<int> _segStart = new List<int>();
        private readonly List<string> _segColor = new List<string>();
        private readonly List<double> _segTrans = new List<double>();

        private readonly string _binTmp;
        private readonly string _jsonTmp;
        private readonly string _binPath;
        private readonly string _jsonPath;
        private System.IO.FileStream _fs;
        private long _offset;                                  // 已寫出的位元組數（不必每個物件 Flush 再問 Position）
        private readonly byte[] _buf = new byte[1 << 16];
        private readonly MeshCollector _col = new MeshCollector();   // 重複使用，避免每個物件重新配置大陣列
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        private readonly List<Entry> _entries = new List<Entry>();
        private double[] _origin;
        private int _failed;

        public int MeshItemCount { get { return _entries.Count; } }
        public int FailedCount { get { return _failed; } }
        public long TotalTriangles;
        public long TotalVertices;
        /// <summary>取網格＋寫檔花的時間（秒），讓使用者知道慢在哪一段。</summary>
        public double Seconds { get { return _clock.Elapsed.TotalSeconds; } }

        // 不要求法線（檢視器自己算）：Navisworks 少算、少傳一組資料。若這版不接受 0，自動改回 eNORMAL。
        internal static bool NoVertexProperties = true;
        public string BinPath { get { return _binPath; } }
        public string JsonPath { get { return _jsonPath; } }

        public MeshWriter(string dir, string baseName)
        {
            _binPath = System.IO.Path.Combine(dir, Exporter.MeshBinFileName(baseName));
            _jsonPath = System.IO.Path.Combine(dir, Exporter.MeshIndexFileName(baseName));
            _binTmp = _binPath + ".tmp";
            _jsonTmp = _jsonPath + ".tmp";
            _fs = new System.IO.FileStream(_binTmp, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None, 1 << 20);
        }

        /// <summary>取出一個物件的網格並寫入。沒有幾何或失敗時不寫、回傳 false。</summary>
        public bool AddItem(int itemIndex, ModelItem item, bool includeDescendantGeometry)
        {
            _clock.Start();
            try
            {
                if (_origin == null)
                {
                    // 以第一個有外框的物件中心當 origin：float32 在遠離原點時精度不夠
                    BoundingBox3D bb = item.BoundingBox();
                    if (bb != null)
                    {
                        _origin = new double[] { (bb.Min.X + bb.Max.X) / 2, (bb.Min.Y + bb.Max.Y) / 2, (bb.Min.Z + bb.Max.Z) / 2 };
                    }
                }
                MeshCollector col = _col;
                try
                {
                    CollectItem(item, includeDescendantGeometry, col);
                }
                catch (Exception)
                {
                    // 不要求法線的呼叫若被這版 Navisworks 拒絕，改用 eNORMAL 重取一次
                    if (!NoVertexProperties) throw;
                    NoVertexProperties = false;
                    try { CollectItem(item, includeDescendantGeometry, col); }
                    catch (Exception)
                    {
                        // 兩種都失敗＝這個物件本身有問題，不是參數的關係，恢復不要求法線
                        NoVertexProperties = true;
                        throw;
                    }
                }
                if (col.TriangleCount == 0) return false;

                // 第一次寫入但沒取得 origin（外框取不到）時，origin 維持 0,0,0
                if (_origin == null) _origin = col.Origin;

                Entry e = new Entry();
                e.Item = itemIndex;
                e.Offset = _offset;
                e.VertexCount = col.VertexCount;
                e.TriangleCount = col.TriangleCount;
                e.Truncated = col.Truncated;
                if (_segStart.Count > 1)
                {
                    e.SegStart = new List<int>(_segStart);
                    e.SegColor = new List<string>(_segColor);
                    e.SegTrans = new List<double>(_segTrans);
                }
                WriteBlock(col.Vertices, col.FloatCount);
                WriteBlock(col.Indices, col.IndexCount);   // int 與 uint 位元相同，索引不會是負數
                _entries.Add(e);
                TotalTriangles += e.TriangleCount;
                TotalVertices += e.VertexCount;
                return true;
            }
            catch (Exception)
            {
                _failed++;
                return false;
            }
            finally
            {
                _clock.Stop();
            }
        }

        private void CollectItem(ModelItem item, bool includeDescendantGeometry, MeshCollector col)
        {
            col.Reset();
            col.Origin = _origin != null ? _origin : new double[3];
            _segStart.Clear(); _segColor.Clear(); _segTrans.Clear();
            if (item.HasGeometry) { Segment(item, col); Collect(item, col); }
            else if (includeDescendantGeometry)
            {
                foreach (ModelItem d in item.DescendantsAndSelf)
                {
                    if (d.HasGeometry) { Segment(d, col); Collect(d, col); }
                    if (col.Truncated) break;
                }
            }
        }

        // 這段幾何的顏色和上一段不同時開新的分段（顏色讀不到就沿用上一段）
        private void Segment(ModelItem geomItem, MeshCollector col)
        {
            string hex; double tr;
            try
            {
                ModelGeometry g = geomItem.Geometry;
                hex = ItemJson.Hex(ItemReader.Rgb(g.ActiveColor));
                tr = Math.Round(g.ActiveTransparency, 4);
            }
            catch (Exception) { return; }
            int n = _segColor.Count;
            if (n > 0 && _segColor[n - 1] == hex && _segTrans[n - 1] == tr) return;
            if (n > 0 && _segStart[n - 1] == col.TriangleCount)
            {
                _segColor[n - 1] = hex; _segTrans[n - 1] = tr;   // 上一段沒有三角形：直接改顏色
                return;
            }
            if (n > 0) col.BreakVertexSharing();
            _segStart.Add(col.TriangleCount); _segColor.Add(hex); _segTrans.Add(tr);
        }

        // 整塊複製成位元組再寫（Windows 為小端序，與檔案格式相同），比逐個數值 BinaryWriter.Write 快很多
        private void WriteBlock(Array data, int count)
        {
            int bytes = count * 4, pos = 0;
            while (pos < bytes)
            {
                int n = Math.Min(bytes - pos, _buf.Length);
                Buffer.BlockCopy(data, pos, _buf, 0, n);
                _fs.Write(_buf, 0, n);
                pos += n;
            }
            _offset += bytes;
        }

        private static void Collect(ModelItem item, MeshCollector col)
        {
            Com.InwOaPath path = ComBridge.ComApiBridge.ToInwOaPath(item);
            // 這份 interop 的 Fragments 集合型別名稱不固定，不直接寫型別名稱，改用 IEnumerable 列舉
            List<object> frags = new List<object>();
            foreach (object fo in (System.Collections.IEnumerable)path.Fragments()) frags.Add(fo);
            Com.nwEVertexProperty props = NoVertexProperties ? (Com.nwEVertexProperty)0 : Com.nwEVertexProperty.eNORMAL;
            foreach (object fo in frags)
            {
                Com.InwOaFragment3 frag = (Com.InwOaFragment3)fo;
                col.Matrix = ReadMatrix(frag);
                frag.GenerateSimplePrimitives(props, col);
                if (col.Truncated) break;
            }
        }

        // 局部座標 → 世界座標的矩陣（16 個數；COM 陣列從 1 起算）；取不到回傳 null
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

        /// <summary>寫出索引檔並把暫存檔換成正式檔名。</summary>
        public void Finish(ExportContext ctx)
        {
            _fs.Flush();
            _fs.Close();
            _fs = null;

            using (System.IO.FileStream fs = new System.IO.FileStream(_jsonTmp, System.IO.FileMode.Create, System.IO.FileAccess.Write))
            using (System.IO.StreamWriter sw = new System.IO.StreamWriter(fs, new UTF8Encoding(false), 65536))
            {
                JsonWriter j = new JsonWriter(sw);
                j.BeginObject(false);
                j.Property("format", "navis-mesh-v1");
                j.Property("binFile", System.IO.Path.GetFileName(_binPath));
                j.Property("modelUnits", ctx.ModelUnits);
                if (ctx.UnitsToMeters > 0) j.Property("unitsToMeters", ctx.UnitsToMeters);
                j.Name("origin");
                j.WritePoint(_origin != null ? _origin : new double[] { 0, 0, 0 });
                j.Property("layout", "每個物件一段：vertexCount*3 個 float32（相對 origin 的世界座標）接 triangleCount*3 個 uint32 索引（物件內編號），小端序");
                j.Property("itemCount", _entries.Count);
                j.Name("items");
                j.BeginArray(false);
                foreach (Entry e in _entries)
                {
                    j.BeginObject(true);
                    j.Property("i", e.Item);
                    j.Property("o", (double)e.Offset);
                    j.Property("v", e.VertexCount);
                    j.Property("t", e.TriangleCount);
                    if (e.Truncated) j.Property("truncated", true);
                    if (e.SegStart != null)
                    {
                        // 顏色分段：[起始三角形, "#rrggbb", 透明度]，到下一段起點為止
                        j.Name("c");
                        j.BeginArray(true);
                        for (int k = 0; k < e.SegStart.Count; k++)
                        {
                            j.BeginArray(true);
                            j.Int(e.SegStart[k]); j.String(e.SegColor[k]); j.Number(e.SegTrans[k]);
                            j.EndArray();
                        }
                        j.EndArray();
                    }
                    j.EndObject();
                }
                j.EndArray();
                j.EndObject();
                sw.Write('\n');
            }
            Replace(_binTmp, _binPath);
            Replace(_jsonTmp, _jsonPath);
        }

        private static void Replace(string tmp, string dest)
        {
            if (System.IO.File.Exists(dest)) System.IO.File.Delete(dest);
            System.IO.File.Move(tmp, dest);
        }

        public void Dispose()
        {
            if (_fs != null) { try { _fs.Close(); } catch (Exception) { } _fs = null; }
            TryDelete(_binTmp);
            TryDelete(_jsonTmp);
        }

        private static void TryDelete(string path)
        {
            try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
            catch (Exception) { }
        }
    }
}
