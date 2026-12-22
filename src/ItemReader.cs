// 把一個 ModelItem 讀成 ItemRecord。唯讀。
// 任何單一欄位讀取失敗都只記錄在 Error，不中斷整個匯出。
using System;
using System.Collections.Generic;
using Autodesk.Navisworks.Api;

namespace NavisPropertyExport
{
    internal sealed class ItemReader
    {
        private const int MaxDepth = 2000;   // 防呆：避免異常的循環父節點造成無窮迴圈

        private int _errorCount;
        public int ErrorCount { get { return _errorCount; } }

        /// <summary>模型樹與來源檔（可為 null：不記錄）。</summary>
        public TreeBuilder Tree;

        // 內部名稱；以「類別內部名稱」比對，不受介面語言影響。
        private const string Sp3dCategoryName = "SP3D";
        private static readonly string[] BuiltInCategories = new string[]
        {
            "LcOaExMaterial",           // 材料
            "LcOpGeometryProperty",     // 幾何圖形旗標
            "LcOdpTimeLinerProperty"    // TimeLiner
        };

        /// <summary>讀取一個物件；被「只匯出 SP3D 節點」篩掉時回傳 null。</summary>
        public ItemRecord Read(ModelItem item, int index, ReadOptions options)
        {
            // 先只比對類別名稱，不讀屬性值，篩掉的節點成本很低
            if (options.OnlySp3dNodes && !HasCategory(item, Sp3dCategoryName)) return null;

            ItemRecord r = new ItemRecord();
            r.Index = index;

            // 顯示名稱 / 類別 / 幾何
            r.DisplayName = Guard(delegate { return item.DisplayName; }, r);
            r.ClassDisplayName = Guard(delegate { return item.ClassDisplayName; }, r);
            try { r.HasGeometry = item.HasGeometry; } catch (Exception ex) { AddError(r, "HasGeometry: " + ex.Message); }

            ReadPath(item, r);
            ReadGuid(item, r);
            ReadColor(item, r);
            ReadBoundingBox(item, r);
            ReadCategories(item, r, options);
            return r;
        }

        private static bool HasCategory(ModelItem item, string name)
        {
            try
            {
                PropertyCategoryCollection cats = item.PropertyCategories;
                if (cats == null) return false;
                foreach (PropertyCategory cat in cats)
                {
                    if (cat.Name == name) return true;
                }
            }
            catch (Exception)
            {
                // 讀不到類別就當作沒有
            }
            return false;
        }

        private static bool IsBuiltIn(string categoryName)
        {
            for (int i = 0; i < BuiltInCategories.Length; i++)
            {
                if (BuiltInCategories[i] == categoryName) return true;
            }
            return false;
        }

        private void ReadPath(ModelItem item, ItemRecord r)
        {
            List<ModelItem> chain = new List<ModelItem>();
            try
            {
                // 從該物件往上走到根，再反轉成「根 → 物件」
                ModelItem cur = item;
                int depth = 0;
                while (cur != null && depth < MaxDepth)
                {
                    chain.Add(cur);
                    r.Path.Add(cur.DisplayName ?? "");
                    cur = cur.Parent;
                    depth++;
                }
                r.Path.Reverse();
                chain.Reverse();
            }
            catch (Exception ex)
            {
                AddError(r, "Path: " + ex.Message);
                return;
            }
            if (Tree == null) return;
            try
            {
                int model;
                r.NodeId = Tree.Add(chain, out model);
                r.ModelIndex = model;
                Tree.Nodes[r.NodeId].ItemIndex = r.Index;
            }
            catch (Exception ex)
            {
                AddError(r, "Tree: " + ex.Message);
            }
        }

        private void ReadGuid(ModelItem item, ItemRecord r)
        {
            try
            {
                Guid g = item.InstanceGuid;
                if (g != Guid.Empty) r.Guid = g.ToString();
            }
            catch (Exception)
            {
                // 沒有 InstanceGuid 不算錯誤
            }
        }

        /// <summary>
        /// 顏色與透明度：物件本身有幾何就用它的，否則用第一個有幾何的子孫（SP3D 節點的幾何通常在子節點）。
        /// ActiveColor＝畫面上目前的顏色（含外觀設定的覆寫），OriginalColor＝檔案原本的顏色。
        /// </summary>
        private void ReadColor(ModelItem item, ItemRecord r)
        {
            try
            {
                ModelGeometry g = GeometryOf(item);
                if (g == null) return;
                r.HasColor = true;
                r.Color = Rgb(g.ActiveColor);
                r.Transparency = g.ActiveTransparency;
                double[] oc = Rgb(g.OriginalColor);
                double ot = g.OriginalTransparency;
                if (oc != null && (!SameColor(oc, r.Color) || Math.Abs(ot - r.Transparency) > 1e-4))
                {
                    r.OriginalColor = oc;
                    r.OriginalTransparency = ot;
                }
                if (r.Color == null) r.HasColor = false;
            }
            catch (Exception ex)
            {
                AddError(r, "Color: " + ex.Message);
            }
        }

        /// <summary>物件本身或第一個有幾何的子孫的 ModelGeometry；沒有為 null。</summary>
        public static ModelGeometry GeometryOf(ModelItem item)
        {
            if (item.HasGeometry) return item.Geometry;
            foreach (ModelItem d in item.Descendants)
            {
                if (d.HasGeometry) return d.Geometry;
            }
            return null;
        }

        public static double[] Rgb(Color c)
        {
            if (c == null) return null;
            return new double[] { c.R, c.G, c.B };
        }

        private static bool SameColor(double[] a, double[] b)
        {
            if (a == null || b == null) return a == b;
            for (int i = 0; i < 3; i++) if (Math.Abs(a[i] - b[i]) > 1e-4) return false;
            return true;
        }

        private void ReadBoundingBox(ModelItem item, ItemRecord r)
        {
            try
            {
                // 【不確定】BoundingBox() 在 2023 為方法（回傳 BoundingBox3D，世界座標）。
                // 若編譯報「BoundingBox 是屬性」請改成 item.BoundingBox（見 docs/manual.zh-TW.md 常見錯誤與排除）。
                BoundingBox3D box = item.BoundingBox();
                if (box == null) return;

                Point3D min = box.Min;
                Point3D max = box.Max;
                double[] a = new double[] { min.X, min.Y, min.Z };
                double[] b = new double[] { max.X, max.Y, max.Z };

                // 空外框通常是 Min > Max 或含 NaN / 極端值，視為沒有外框
                if (!IsFinite(a) || !IsFinite(b)) return;
                if (a[0] > b[0] || a[1] > b[1] || a[2] > b[2]) return;

                r.HasBoundingBox = true;
                r.BoxMin = a;
                r.BoxMax = b;
            }
            catch (Exception ex)
            {
                AddError(r, "BoundingBox: " + ex.Message);
            }
        }

        private void ReadCategories(ModelItem item, ItemRecord r, ReadOptions options)
        {
            PropertyCategoryCollection cats;
            try
            {
                cats = item.PropertyCategories;
            }
            catch (Exception ex)
            {
                AddError(r, "PropertyCategories: " + ex.Message);
                return;
            }
            if (cats == null) return;

            try
            {
                foreach (PropertyCategory cat in cats)
                {
                    CategoryRecord cr = new CategoryRecord();
                    try { cr.Name = cat.Name; } catch (Exception ex) { AddError(r, "Category.Name: " + ex.Message); }
                    if (options.SkipBuiltInCategories && IsBuiltIn(cr.Name)) continue;
                    try { cr.DisplayName = cat.DisplayName; } catch (Exception ex) { AddError(r, "Category.DisplayName: " + ex.Message); }
                    r.Categories.Add(cr);

                    try
                    {
                        foreach (DataProperty prop in cat.Properties)
                        {
                            cr.Properties.Add(ReadProperty(prop));
                        }
                    }
                    catch (Exception ex)
                    {
                        AddError(r, "Category '" + cr.Name + "' properties: " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                AddError(r, "Categories: " + ex.Message);
            }
        }

        private PropertyRecord ReadProperty(DataProperty prop)
        {
            PropertyRecord p = new PropertyRecord();
            try { p.DisplayName = prop.DisplayName; } catch (Exception ex) { SetError(p, "DisplayName: " + ex.Message); }
            try { p.Name = prop.Name; } catch (Exception ex) { SetError(p, "Name: " + ex.Message); }

            VariantData v;
            try { v = prop.Value; }
            catch (Exception ex) { SetError(p, "Value: " + ex.Message); return p; }
            if (v == null) { p.ValueType = "None"; return p; }

            try { p.ValueType = v.DataType.ToString(); } catch (Exception ex) { SetError(p, "DataType: " + ex.Message); }
            try
            {
                FillRawValue(v, p);
            }
            catch (Exception ex)
            {
                // 原始值取不到時退回顯示字串（僅 IsDisplayString 時才可呼叫 ToDisplayString）
                SetError(p, "RawValue: " + ex.Message);
                p.Kind = ValueKind.String;
                p.StringValue = SafeDisplayString(v);
            }

            // 實機驗證：ToDisplayString() 只在 IsDisplayString 為 true 時可用，
            // 其他型別（Boolean、Double、NamedConstant…）會丟 "Not supported if '!IsDisplayString'"。
            // 所以非字串型別的 displayValue 由原始值格式化而來。
            try { p.DisplayValue = BuildDisplayValue(v, p); } catch (Exception ex) { SetError(p, "DisplayValue: " + ex.Message); }
            return p;
        }

        // 依 VariantDataType 取原始值。
        // 【不確定】列舉成員名稱以 2023 API 為準（None、Boolean、Int32、Double、DoubleLength、
        // DoubleAngle、DoubleArea、DoubleVolume、DateTime、DisplayString、IdentifierString、
        // NamedConstant、Point2D、Point3D）。編譯報找不到成員時，用 tools\dump-api.ps1 核對。
        // 【不確定】DoubleLength 的 ToDouble() 是否為模型單位的原始數字；DoubleAngle 通常是弧度。
        private static void FillRawValue(VariantData v, PropertyRecord p)
        {
            switch (v.DataType)
            {
                case VariantDataType.None:
                    p.Kind = ValueKind.Null;
                    break;
                case VariantDataType.Boolean:
                    p.Kind = ValueKind.Boolean;
                    p.BoolValue = v.ToBoolean();
                    break;
                case VariantDataType.Int32:
                    p.Kind = ValueKind.Number;
                    p.NumberValue = v.ToInt32();
                    break;
                case VariantDataType.Double:
                case VariantDataType.DoubleLength:
                case VariantDataType.DoubleAngle:
                case VariantDataType.DoubleArea:
                case VariantDataType.DoubleVolume:
                    p.Kind = ValueKind.Number;
                    p.NumberValue = v.ToDouble();
                    break;
                case VariantDataType.DateTime:
                    p.Kind = ValueKind.String;
                    p.StringValue = v.ToDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case VariantDataType.NamedConstant:
                    p.Kind = ValueKind.String;
                    p.StringValue = v.ToNamedConstant().Name;
                    break;
                case VariantDataType.Point3D:
                    Point3D p3 = v.ToPoint3D();
                    p.Kind = ValueKind.Point;
                    p.PointValue = new double[] { p3.X, p3.Y, p3.Z };
                    break;
                case VariantDataType.Point2D:
                    Point2D p2 = v.ToPoint2D();
                    p.Kind = ValueKind.Point;
                    p.PointValue = new double[] { p2.X, p2.Y };
                    break;
                default:
                    // DisplayString、IdentifierString 與其他未預期型別
                    p.Kind = ValueKind.String;
                    p.StringValue = SafeDisplayString(v);
                    break;
            }
        }

        // ---------- 小工具 ----------

        private static string SafeDisplayString(VariantData v)
        {
            if (v.IsDisplayString) return v.ToDisplayString();
            return null;
        }

        private static string BuildDisplayValue(VariantData v, PropertyRecord p)
        {
            if (v.IsDisplayString)
            {
                try { return v.ToDisplayString(); } catch (Exception) { /* 落到下面用原始值 */ }
            }
            switch (p.Kind)
            {
                case ValueKind.Boolean:
                    return p.BoolValue ? "True" : "False";
                case ValueKind.Number:
                    return p.NumberValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                case ValueKind.String:
                    return p.StringValue;
                case ValueKind.Point:
                    string[] parts = new string[p.PointValue.Length];
                    for (int i = 0; i < parts.Length; i++)
                        parts[i] = p.PointValue[i].ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                    return string.Join(", ", parts);
                default:
                    return null;
            }
        }

        private delegate string StringGetter();

        private string Guard(StringGetter getter, ItemRecord r)
        {
            try { return getter(); }
            catch (Exception ex) { AddError(r, ex.Message); return null; }
        }

        private static bool IsFinite(double[] v)
        {
            for (int i = 0; i < v.Length; i++)
            {
                if (double.IsNaN(v[i]) || double.IsInfinity(v[i])) return false;
                if (Math.Abs(v[i]) > 1e30) return false;   // 空外框常以極大值表示
            }
            return true;
        }

        private void AddError(ItemRecord r, string msg)
        {
            _errorCount++;
            r.Error = r.Error == null ? msg : r.Error + "; " + msg;
        }

        private void SetError(PropertyRecord p, string msg)
        {
            _errorCount++;
            p.Error = p.Error == null ? msg : p.Error + "; " + msg;
        }
    }
}
