// 把一個 ModelItem 讀成 ItemRecord。唯讀。
// 任何單一欄位讀取失敗都只記錄在 Error，不中斷整個匯出。
using System;
using Autodesk.Navisworks.Api;

namespace NavisPropertyExport
{
    internal sealed class ItemReader
    {
        private const int MaxDepth = 2000;   // 防呆：避免異常的循環父節點造成無窮迴圈

        private int _errorCount;
        public int ErrorCount { get { return _errorCount; } }

        public ItemRecord Read(ModelItem item, int index)
        {
            ItemRecord r = new ItemRecord();
            r.Index = index;

            // 顯示名稱 / 類別 / 幾何
            r.DisplayName = Guard(delegate { return item.DisplayName; }, r);
            r.ClassDisplayName = Guard(delegate { return item.ClassDisplayName; }, r);
            try { r.HasGeometry = item.HasGeometry; } catch (Exception ex) { AddError(r, "HasGeometry: " + ex.Message); }

            // 【不確定】InstanceGuid 型別為 System.Guid；多數節點可能是全零。
            try { r.InstanceGuid = item.InstanceGuid.ToString(); } catch (Exception ex) { AddError(r, "InstanceGuid: " + ex.Message); }

            ReadPath(item, r);
            ReadBoundingBox(item, r);
            ReadCategories(item, r);
            return r;
        }

        private void ReadPath(ModelItem item, ItemRecord r)
        {
            try
            {
                // 從該物件往上走到根，再反轉成「根 → 物件」
                ModelItem cur = item;
                int depth = 0;
                while (cur != null && depth < MaxDepth)
                {
                    r.Path.Add(cur.DisplayName ?? "");
                    cur = cur.Parent;
                    depth++;
                }
                r.Path.Reverse();
            }
            catch (Exception ex)
            {
                AddError(r, "Path: " + ex.Message);
            }
        }

        private void ReadBoundingBox(ModelItem item, ItemRecord r)
        {
            try
            {
                // 【不確定】BoundingBox() 在 2023 為方法（回傳 BoundingBox3D，世界座標）。
                // 若編譯報「BoundingBox 是屬性」請改成 item.BoundingBox（見 README 疑難排解）。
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

        private void ReadCategories(ModelItem item, ItemRecord r)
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
                    try { cr.DisplayName = cat.DisplayName; } catch (Exception ex) { AddError(r, "Category.DisplayName: " + ex.Message); }
                    try { cr.Name = cat.Name; } catch (Exception ex) { AddError(r, "Category.Name: " + ex.Message); }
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
            try { p.DisplayValue = v.ToDisplayString(); } catch (Exception ex) { SetError(p, "DisplayValue: " + ex.Message); }

            try
            {
                FillRawValue(v, p);
            }
            catch (Exception ex)
            {
                // 原始值取不到時退回顯示字串
                SetError(p, "RawValue: " + ex.Message);
                p.Kind = ValueKind.String;
                p.StringValue = p.DisplayValue;
            }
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
                    // DisplayString、IdentifierString 與其他未預期型別：用顯示字串
                    p.Kind = ValueKind.String;
                    p.StringValue = v.ToDisplayString();
                    break;
            }
        }

        // ---------- 小工具 ----------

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
