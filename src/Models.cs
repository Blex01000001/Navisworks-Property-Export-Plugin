// 純資料類別：ItemReader 填入，JsonWriter / SummaryBuilder 讀取。
// 不引用 Navisworks 命名空間，方便獨立檢查。
// 注意：本專案相容 C# 5（csc.exe v4.0.30319），不可使用 $""、?.、nameof、運算式主體成員等語法。
using System.Collections.Generic;

namespace NavisPropertyExport
{
    internal enum ValueKind
    {
        Null = 0,
        Boolean = 1,
        Number = 2,
        String = 3,
        Point = 4
    }

    internal sealed class PropertyRecord
    {
        public string DisplayName;
        public string Name;

        /// <summary>VariantData.ToDisplayString() 的結果；讀取失敗時為 null。</summary>
        public string DisplayValue;

        /// <summary>VariantDataType 的名稱，例如 DisplayString、DoubleLength。</summary>
        public string ValueType;

        public ValueKind Kind;
        public bool BoolValue;
        public double NumberValue;
        public string StringValue;

        /// <summary>Point2D / Point3D 的座標（長度 2 或 3）。</summary>
        public double[] PointValue;

        /// <summary>讀取這個屬性時發生的錯誤訊息；沒有錯誤為 null。</summary>
        public string Error;
    }

    internal sealed class CategoryRecord
    {
        public string DisplayName;
        public string Name;
        public List<PropertyRecord> Properties = new List<PropertyRecord>();
    }

    internal sealed class ItemRecord
    {
        public int Index;
        public List<string> Path = new List<string>();
        public string DisplayName;
        public string ClassDisplayName;
        public bool HasGeometry;

        /// <summary>外框範圍；無法取得或為空時 HasBoundingBox 為 false。</summary>
        public bool HasBoundingBox;
        public double[] BoxMin;   // x, y, z
        public double[] BoxMax;   // x, y, z

        public List<CategoryRecord> Categories = new List<CategoryRecord>();

        /// <summary>讀取這個物件時（路徑、外框等）發生的錯誤；沒有為 null。</summary>
        public string Error;
    }

    internal sealed class ExportContext
    {
        public string Directory;

        /// <summary>輸出檔名的前綴（使用者在儲存視窗輸入的名稱）；各檔為 前綴.properties.json、前綴.summary.csv、前綴.meshes.json、前綴.meshes.bin。</summary>
        public string BaseName;
        public string SourceFile;
        public string ModelUnits;
        public bool IncludeDescendants;

        /// <summary>只匯出有 SP3D 屬性類別的節點（略過純幾何葉節點等）。</summary>
        public bool OnlySp3dNodes;

        /// <summary>略過材料、幾何旗標、TimeLiner 這三個 Navisworks 內建類別。</summary>
        public bool SkipBuiltInCategories;

        /// <summary>同時匯出三角網格（meshes.bin / meshes.json）。</summary>
        public bool ExportMeshes;
    }

    internal sealed class ReadOptions
    {
        public bool OnlySp3dNodes;
        public bool SkipBuiltInCategories;
    }

    internal sealed class ExportResult
    {
        public bool Cancelled;
        /// <summary>實際寫出的物件數。</summary>
        public int ItemCount;

        /// <summary>掃描過的節點數（含被篩選掉的）。</summary>
        public int ScannedCount;
        public int CategoryCount;
        public int ErrorCount;
        public double ElapsedSeconds;
        public string JsonPath;
        public string CsvPath;

        /// <summary>網格匯出結果（未啟用時為 0 / null）。</summary>
        public int MeshItemCount;
        public int MeshFailedCount;
        public long MeshTriangleCount;
        public double MeshSeconds;
        public string MeshBinPath;
        public string MeshJsonPath;
    }
}
