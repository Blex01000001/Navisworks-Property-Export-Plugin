// 模型樹與來源檔：匯出物件和它們所有上層節點（檔案 → 區域 → 管線號 → 管件…）各給一個編號與父節點，
// 檢視器才能畫出和 Navisworks 一樣的樹狀結構，同名節點也分得開。
// 來源檔：往上找第一個「是某個 Model 根節點」的節點（HasModel），記錄該 Model 的 FileName、SourceFileName、Units。
// 唯讀，不修改模型。注意：本專案相容 C# 5。
using System;
using System.Collections.Generic;
using Autodesk.Navisworks.Api;

namespace NavisPropertyExport
{
    internal sealed class TreeBuilder
    {
        // 【不確定】ModelItem 是否以底層節點覆寫 Equals/GetHashCode。若沒有，同一個上層節點會被當成不同節點，
        // 樹會多出重複的中間層（不影響物件本身）。請在公司電腦確認 tree 裡的節點數是否合理。
        private readonly Dictionary<ModelItem, int> _ids = new Dictionary<ModelItem, int>();
        public readonly List<TreeNode> Nodes = new List<TreeNode>();
        public readonly List<ModelItem> NodeItems = new List<ModelItem>();
        public readonly List<ModelInfo> Models = new List<ModelInfo>();
        private List<List<int>> _children;

        /// <summary>
        /// chain：從根到物件（含物件本身）的節點。為還沒有編號的節點建立節點，回傳物件本身的節點編號，
        /// 並在 modelIndex 傳回物件所屬的來源檔編號（找不到為 -1）。
        /// </summary>
        public int Add(List<ModelItem> chain, out int modelIndex)
        {
            modelIndex = -1;
            int parent = -1;
            for (int i = 0; i < chain.Count; i++)
            {
                ModelItem m = chain[i];
                int id;
                if (!_ids.TryGetValue(m, out id))
                {
                    TreeNode n = new TreeNode();
                    n.Id = Nodes.Count;
                    n.Parent = parent;
                    try { n.Name = m.DisplayName; } catch (Exception) { }
                    try { n.ClassName = m.ClassDisplayName; } catch (Exception) { }
                    try { n.Hidden = m.IsHidden; } catch (Exception) { }
                    n.ModelIndex = ModelOf(m, n.Id);
                    Nodes.Add(n);
                    NodeItems.Add(m);
                    _ids[m] = n.Id;
                    id = n.Id;
                }
                if (Nodes[id].ModelIndex >= 0) modelIndex = Nodes[id].ModelIndex;   // 最內層的來源檔（NWD 內再附加的 NWC 以內層為準）
                parent = id;
            }
            return parent;
        }

        /// <summary>這個節點是某個 Model 的根節點時登記來源檔並回傳編號，否則 -1。</summary>
        private int ModelOf(ModelItem m, int nodeId)
        {
            try
            {
                // 【不確定】ModelItem.HasModel／ModelItem.Model：節點是某個載入檔案（Model）的根節點時才有。
                if (!m.HasModel) return -1;
                Model model = m.Model;
                if (model == null) return -1;
                string file = null, source = null, units = null;
                try { file = model.FileName; } catch (Exception) { }
                try { source = model.SourceFileName; } catch (Exception) { }
                try { units = model.Units.ToString(); } catch (Exception) { }
                ModelInfo info = new ModelInfo();
                info.FileName = file;
                info.SourceFileName = source;
                info.Units = units;
                info.UnitsToMeters = UnitScale.ToMeters(units);
                info.RootNode = nodeId;
                Models.Add(info);
                return Models.Count - 1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        public bool TryGetNode(ModelItem m, out int id)
        {
            return _ids.TryGetValue(m, out id);
        }

        /// <summary>節點底下（含自己）所有被匯出的物件 index。</summary>
        public void CollectItems(int nodeId, List<int> into)
        {
            if (_children == null)
            {
                _children = new List<List<int>>(Nodes.Count);
                for (int i = 0; i < Nodes.Count; i++) _children.Add(null);
                for (int i = 0; i < Nodes.Count; i++)
                {
                    int p = Nodes[i].Parent;
                    if (p < 0) continue;
                    if (_children[p] == null) _children[p] = new List<int>();
                    _children[p].Add(i);
                }
            }
            Stack<int> st = new Stack<int>();
            st.Push(nodeId);
            while (st.Count > 0)
            {
                int n = st.Pop();
                if (Nodes[n].ItemIndex >= 0) into.Add(Nodes[n].ItemIndex);
                List<int> ch = _children[n];
                if (ch != null) for (int i = ch.Count - 1; i >= 0; i--) st.Push(ch[i]);
            }
        }

        public void Write(JsonWriter j)
        {
            j.Name("models");
            j.BeginArray(false);
            for (int i = 0; i < Models.Count; i++)
            {
                ModelInfo m = Models[i];
                j.BeginObject(true);
                j.Property("index", i);
                j.Property("fileName", m.FileName);
                j.Property("sourceFileName", m.SourceFileName);
                j.Property("units", m.Units);
                if (m.UnitsToMeters > 0) j.Property("unitsToMeters", m.UnitsToMeters);
                j.Property("node", m.RootNode);
                j.EndObject();
            }
            j.EndArray();

            // 每個節點一行：id、p（父節點，根為 -1）、name、cls（類別名稱）、可選 item（匯出的 index）、model（來源檔根節點）、hidden
            j.Name("tree");
            j.BeginArray(false);
            for (int i = 0; i < Nodes.Count; i++)
            {
                TreeNode n = Nodes[i];
                j.BeginObject(true);
                j.Property("id", n.Id);
                j.Property("p", n.Parent);
                j.Property("name", n.Name);
                if (!string.IsNullOrEmpty(n.ClassName)) j.Property("cls", n.ClassName);
                if (n.ItemIndex >= 0) j.Property("item", n.ItemIndex);
                if (n.ModelIndex >= 0) j.Property("model", n.ModelIndex);
                if (n.Hidden) j.Property("hidden", true);
                j.EndObject();
            }
            j.EndArray();
        }
    }

    /// <summary>Navisworks Units 列舉名稱 → 公尺。</summary>
    internal static class UnitScale
    {
        public static double ToMeters(string units)
        {
            switch (units)
            {
                case "Meters": return 1;
                case "Centimeters": return 0.01;
                case "Millimeters": return 0.001;
                case "Micrometers": return 1e-6;
                case "Kilometers": return 1000;
                case "Feet": return 0.3048;
                case "Inches": return 0.0254;
                case "Yards": return 0.9144;
                case "Miles": return 1609.344;
                case "Mils": return 0.0000254;
                case "Microinches": return 0.0000000254;
                default: return 0;
            }
        }
    }
}
