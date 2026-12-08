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
        public string InstanceGuid;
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
        public string SourceFile;
        public string ModelUnits;
        public bool IncludeDescendants;
    }

    internal sealed class ExportResult
    {
        public bool Cancelled;
        public int ItemCount;
        public int CategoryCount;
        public int ErrorCount;
        public double ElapsedSeconds;
        public string JsonPath;
        public string CsvPath;
    }
}
