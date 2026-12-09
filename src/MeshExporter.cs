// 選用功能：把物件的三角網格寫成 meshes.bin（二進位）與 meshes.json（索引）。
// 做法已在實機驗證（見 meshtest/）：ComApiBridge.ToInwOaPath → Fragments → GenerateSimplePrimitives，
// 座標用 fragment 的 LocalToWorld 矩陣轉成世界座標（單位與 ModelItem 外框相同）。
// 只讀取，不修改模型。單一物件失敗只記錄，不中斷整個匯出。
// 注意：本專案相容 C# 5。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Autodesk.Navisworks.Api;
using ComBridge = Autodesk.Navisworks.Api.ComApi;           // ComApiBridge 在 Autodesk.Navisworks.ComApi.dll
using Com = Autodesk.Navisworks.Api.Interop.ComApi;         // InwOa* 型別在 Autodesk.Navisworks.Interop.ComApi.dll

namespace NavisPropertyExport
{
    /// <summary>三角形回呼：頂點先做世界座標轉換，再以相同座標合併（共用頂點）。</summary>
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

        private readonly Dictionary<Key, int> _map = new Dictionary<Key, int>();
        public readonly List<float> Vertices = new List<float>();   // x,y,z 連續（已減去 origin）
        public readonly List<int> Indices = new List<int>();        // 每 3 個一個三角形
        public double[] Matrix;                                     // 目前 fragment 的矩陣（16 個數，column-major 排列）
        public double[] Origin = new double[3];
        public int MaxTriangles = 200000;
        public bool Truncated;

        public int TriangleCount { get { return Indices.Count / 3; } }
        public int VertexCount { get { return Vertices.Count / 3; } }

        private int AddVertex(Com.InwSimpleVertex v)
        {
            Array c = (Array)(object)v.coord;   // COM 陣列從 1 起算
            double x = Convert.ToDouble(c.GetValue(1), CultureInfo.InvariantCulture);
            double y = Convert.ToDouble(c.GetValue(2), CultureInfo.InvariantCulture);
            double z = Convert.ToDouble(c.GetValue(3), CultureInfo.InvariantCulture);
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
                idx = _map.Count;
                _map[k] = idx;
                Vertices.Add(k.X); Vertices.Add(k.Y); Vertices.Add(k.Z);
            }
            return idx;
        }

        public void Triangle(Com.InwSimpleVertex v1, Com.InwSimpleVertex v2, Com.InwSimpleVertex v3)
        {
            if (TriangleCount >= MaxTriangles) { Truncated = true; return; }
            int a = AddVertex(v1), b = AddVertex(v2), c = AddVertex(v3);
            if (a == b || b == c || a == c) return;   // 退化三角形
            Indices.Add(a); Indices.Add(b); Indices.Add(c);
        }
        public void Line(Com.InwSimpleVertex v1, Com.InwSimpleVertex v2) { }
        public void Point(Com.InwSimpleVertex v1) { }
        public void SnapPoint(Com.InwSimpleVertex v1) { }
    }

    /// <summary>
    /// 串流寫出 meshes.bin：每個物件一段，依序為 float32 頂點（x,y,z）與 uint32 索引（該物件內的編號），小端序。
    /// 索引檔 meshes.json 記錄每段的位元組位置，在 Finish() 時才寫。
    /// </summary>
    internal sealed class MeshWriter : IDisposable
    {
        public const string BinFileName = "meshes.bin";
        public const string IndexFileName = "meshes.json";

        private sealed class Entry
        {
            public int Item; public long Offset; public int VertexCount; public int TriangleCount; public bool Truncated;
        }

        private readonly string _binTmp;
        private readonly string _jsonTmp;
        private readonly string _binPath;
        private readonly string _jsonPath;
        private System.IO.FileStream _fs;
        private System.IO.BinaryWriter _bw;
        private readonly List<Entry> _entries = new List<Entry>();
        private double[] _origin;
        private int _failed;

        public int MeshItemCount { get { return _entries.Count; } }
        public int FailedCount { get { return _failed; } }
        public long TotalTriangles;
        public long TotalVertices;
        public string BinPath { get { return _binPath; } }
        public string JsonPath { get { return _jsonPath; } }

        public MeshWriter(string dir)
        {
            _binPath = System.IO.Path.Combine(dir, BinFileName);
            _jsonPath = System.IO.Path.Combine(dir, IndexFileName);
            _binTmp = _binPath + ".tmp";
            _jsonTmp = _jsonPath + ".tmp";
            _fs = new System.IO.FileStream(_binTmp, System.IO.FileMode.Create, System.IO.FileAccess.Write);
            _bw = new System.IO.BinaryWriter(new System.IO.BufferedStream(_fs, 1 << 20));
        }

        /// <summary>取出一個物件的網格並寫入。沒有幾何或失敗時不寫、回傳 false。</summary>
        public bool AddItem(int itemIndex, ModelItem item, bool includeDescendantGeometry)
        {
            try
            {
                MeshCollector col = new MeshCollector();
                if (_origin == null)
                {
                    // 以第一個有外框的物件中心當 origin：float32 在遠離原點時精度不夠
                    BoundingBox3D bb = item.BoundingBox();
                    if (bb != null)
                    {
                        _origin = new double[] { (bb.Min.X + bb.Max.X) / 2, (bb.Min.Y + bb.Max.Y) / 2, (bb.Min.Z + bb.Max.Z) / 2 };
                    }
                }
                if (_origin != null) col.Origin = _origin;

                if (item.HasGeometry) Collect(item, col);
                else if (includeDescendantGeometry)
                {
                    foreach (ModelItem d in item.DescendantsAndSelf)
                    {
                        if (d.HasGeometry) Collect(d, col);
                        if (col.Truncated) break;
                    }
                }
                if (col.TriangleCount == 0) return false;

                // 第一次寫入但沒取得 origin（外框取不到）時，origin 維持 0,0,0
                if (_origin == null) _origin = col.Origin;

                _bw.Flush();
                Entry e = new Entry();
                e.Item = itemIndex;
                e.Offset = _fs.Position;
                e.VertexCount = col.VertexCount;
                e.TriangleCount = col.TriangleCount;
                e.Truncated = col.Truncated;
                for (int i = 0; i < col.Vertices.Count; i++) _bw.Write(col.Vertices[i]);
                for (int i = 0; i < col.Indices.Count; i++) _bw.Write((uint)col.Indices[i]);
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
        }

        private static void Collect(ModelItem item, MeshCollector col)
        {
            Com.InwOaPath path = ComBridge.ComApiBridge.ToInwOaPath(item);
            // 這份 interop 的 Fragments 集合型別名稱不固定，不直接寫型別名稱，改用 IEnumerable 列舉
            List<object> frags = new List<object>();
            foreach (object fo in (System.Collections.IEnumerable)path.Fragments()) frags.Add(fo);
            foreach (object fo in frags)
            {
                Com.InwOaFragment3 frag = (Com.InwOaFragment3)fo;
                col.Matrix = ReadMatrix(frag);
                frag.GenerateSimplePrimitives(Com.nwEVertexProperty.eNORMAL, col);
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
            _bw.Flush();
            _bw.Close();
            _fs = null;
            _bw = null;

            using (System.IO.FileStream fs = new System.IO.FileStream(_jsonTmp, System.IO.FileMode.Create, System.IO.FileAccess.Write))
            using (System.IO.StreamWriter sw = new System.IO.StreamWriter(fs, new UTF8Encoding(false), 65536))
            {
                JsonWriter j = new JsonWriter(sw);
                j.BeginObject(false);
                j.Property("format", "navis-mesh-v1");
                j.Property("binFile", BinFileName);
                j.Property("modelUnits", ctx.ModelUnits);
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
            if (_bw != null) { try { _bw.Close(); } catch (Exception) { } _bw = null; _fs = null; }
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
