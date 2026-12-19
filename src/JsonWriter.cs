// 自寫的串流式 JSON 輸出，不依賴 System.Web.Extensions。
// 優點：不會把整份資料放進記憶體；NaN / Infinity 與控制字元由這裡統一處理。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace NavisPropertyExport
{
    internal sealed class JsonWriter
    {
        private sealed class Level
        {
            public bool HasItems;
            public bool Inline;
        }

        private readonly TextWriter _w;
        private readonly List<Level> _stack = new List<Level>();
        private bool _afterName;

        public JsonWriter(TextWriter writer)
        {
            _w = writer;
        }

        // ---------- 結構 ----------

        public void BeginObject(bool inline)
        {
            BeforeValue();
            _w.Write('{');
            Push(inline);
        }

        public void EndObject()
        {
            End('}');
        }

        public void BeginArray(bool inline)
        {
            BeforeValue();
            _w.Write('[');
            Push(inline);
        }

        public void EndArray()
        {
            End(']');
        }

        public void Name(string name)
        {
            BeforeElement();
            WriteString(name);
            _w.Write(": ");
            _afterName = true;
        }

        // ---------- 值 ----------

        public void String(string value)
        {
            BeforeValue();
            if (value == null) { _w.Write("null"); return; }
            WriteString(value);
        }

        public void Number(double value)
        {
            BeforeValue();
            // JSON 不允許 NaN / Infinity
            if (double.IsNaN(value) || double.IsInfinity(value)) { _w.Write("null"); return; }
            _w.Write(value.ToString("R", CultureInfo.InvariantCulture));
        }

        public void Int(int value)
        {
            BeforeValue();
            _w.Write(value.ToString(CultureInfo.InvariantCulture));
        }

        public void Bool(bool value)
        {
            BeforeValue();
            _w.Write(value ? "true" : "false");
        }

        public void Null()
        {
            BeforeValue();
            _w.Write("null");
        }

        // ---------- 便利方法 ----------

        public void Property(string name, string value) { Name(name); String(value); }
        public void Property(string name, bool value) { Name(name); Bool(value); }
        public void Property(string name, int value) { Name(name); Int(value); }
        public void Property(string name, double value) { Name(name); Number(value); }

        public void WritePoint(double[] p)
        {
            if (p == null) { Null(); return; }
            BeginObject(true);
            Property("x", p[0]);
            Property("y", p[1]);
            if (p.Length > 2) Property("z", p[2]);
            EndObject();
        }

        // ---------- 內部 ----------

        private void Push(bool inline)
        {
            Level l = new Level();
            l.Inline = inline || CurrentInline();
            _stack.Add(l);
        }

        private void End(char closer)
        {
            Level l = _stack[_stack.Count - 1];
            _stack.RemoveAt(_stack.Count - 1);
            if (l.HasItems) { if (l.Inline) _w.Write(' '); else NewLine(); }
            _w.Write(closer);
        }

        private bool CurrentInline()
        {
            return _stack.Count > 0 && _stack[_stack.Count - 1].Inline;
        }

        // 物件的每個成員、陣列的每個元素之前：補逗號與換行
        private void BeforeElement()
        {
            if (_stack.Count == 0) return;
            Level l = _stack[_stack.Count - 1];
            if (l.HasItems) _w.Write(l.Inline ? ", " : ",");
            else if (l.Inline) _w.Write(' ');
            l.HasItems = true;
            if (!l.Inline) NewLine();
        }

        // 值之前：若前面剛寫完屬性名稱就不需再補逗號
        private void BeforeValue()
        {
            if (_afterName) { _afterName = false; return; }
            BeforeElement();
        }

        private void NewLine()
        {
            _w.Write('\n');
            for (int i = 0; i < _stack.Count; i++) _w.Write("  ");
        }

        private void WriteString(string s)
        {
            _w.Write('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': _w.Write("\\\""); break;
                    case '\\': _w.Write("\\\\"); break;
                    case '\n': _w.Write("\\n"); break;
                    case '\r': _w.Write("\\r"); break;
                    case '\t': _w.Write("\\t"); break;
                    case '\b': _w.Write("\\b"); break;
                    case '\f': _w.Write("\\f"); break;
                    default:
                        if (c < 0x20)
                        {
                            _w.Write("\\u");
                            _w.Write(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            _w.Write(c);
                        }
                        break;
                }
            }
            _w.Write('"');
        }
    }

    /// <summary>把 ItemRecord 轉成 properties.json 裡 items[] 的一個元素。</summary>
    internal static class ItemJson
    {
        public static void Write(JsonWriter j, ItemRecord item)
        {
            j.BeginObject(false);
            j.Property("index", item.Index);

            j.Name("path");
            j.BeginArray(true);
            for (int i = 0; i < item.Path.Count; i++) j.String(item.Path[i]);
            j.EndArray();

            j.Property("displayName", item.DisplayName);
            j.Property("classDisplayName", item.ClassDisplayName);
            j.Property("hasGeometry", item.HasGeometry);
            if (item.NodeId >= 0) j.Property("node", item.NodeId);
            if (item.ModelIndex >= 0) j.Property("model", item.ModelIndex);
            if (item.Guid != null) j.Property("guid", item.Guid);
            if (item.HasColor)
            {
                // 顏色寫成 #rrggbb；透明度 0＝不透明、1＝全透明（與 Navisworks 相同）
                j.Property("color", Hex(item.Color));
                j.Property("transparency", Math.Round(item.Transparency, 4));
                if (item.OriginalColor != null)
                {
                    j.Property("originalColor", Hex(item.OriginalColor));
                    j.Property("originalTransparency", Math.Round(item.OriginalTransparency, 4));
                }
            }

            j.Name("boundingBox");
            if (item.HasBoundingBox)
            {
                j.BeginObject(true);
                j.Name("min"); j.WritePoint(item.BoxMin);
                j.Name("max"); j.WritePoint(item.BoxMax);
                j.EndObject();
            }
            else
            {
                j.Null();
            }

            if (item.Error != null) j.Property("error", item.Error);

            j.Name("categories");
            j.BeginArray(false);
            for (int c = 0; c < item.Categories.Count; c++)
            {
                CategoryRecord cat = item.Categories[c];
                j.BeginObject(false);
                j.Property("displayName", cat.DisplayName);
                j.Property("name", cat.Name);
                j.Name("properties");
                j.BeginArray(false);
                for (int p = 0; p < cat.Properties.Count; p++) WriteProperty(j, cat.Properties[p]);
                j.EndArray();
                j.EndObject();
            }
            j.EndArray();

            j.EndObject();
        }

        /// <summary>0～1 的 RGB → "#rrggbb"。</summary>
        public static string Hex(double[] rgb)
        {
            StringBuilder sb = new StringBuilder("#", 7);
            for (int i = 0; i < 3; i++)
            {
                int v = (int)Math.Round(Math.Max(0, Math.Min(1, rgb[i])) * 255);
                sb.Append(v.ToString("x2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static void WriteProperty(JsonWriter j, PropertyRecord p)
        {
            j.BeginObject(true);
            j.Property("displayName", p.DisplayName);
            j.Property("name", p.Name);
            j.Property("displayValue", p.DisplayValue);
            j.Property("valueType", p.ValueType);
            j.Name("value");
            switch (p.Kind)
            {
                case ValueKind.Boolean: j.Bool(p.BoolValue); break;
                case ValueKind.Number: j.Number(p.NumberValue); break;
                case ValueKind.String: j.String(p.StringValue); break;
                case ValueKind.Point: j.WritePoint(p.PointValue); break;
                default: j.Null(); break;
            }
            if (p.Error != null) j.Property("error", p.Error);
            j.EndObject();
        }
    }
}
