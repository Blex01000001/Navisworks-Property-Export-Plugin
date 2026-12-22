// 選集（Selection Set）與搜尋集（Search Set）：列出所有集合（含資料夾路徑），取成員並對到匯出物件。
// 唯讀，不修改模型。注意：本專案相容 C# 5。
using System;
using System.Collections.Generic;
using Autodesk.Navisworks.Api;

namespace NavisPropertyExport
{
    internal sealed class SetInfo
    {
        public string Name;
        public List<string> Folder = new List<string>();
        public SelectionSet Set;
        public bool IsSearch;

        /// <summary>顯示用名稱：資料夾 / 名稱。</summary>
        public string Label
        {
            get
            {
                List<string> p = new List<string>(Folder);
                p.Add(Name ?? "");
                return string.Join(" / ", p.ToArray());
            }
        }
    }

    internal static class SetReader
    {
        /// <summary>文件裡所有的選集與搜尋集（深度優先、依面板上的順序）。讀不到時回傳空清單。</summary>
        public static List<SetInfo> List(Document doc)
        {
            List<SetInfo> list = new List<SetInfo>();
            try
            {
                // 【不確定】Document.SelectionSets.RootItem 是 FolderItem，Children 是 SavedItemCollection
                FolderItem root = doc.SelectionSets.RootItem;
                if (root != null) Walk(root, new List<string>(), list);
            }
            catch (Exception)
            {
                // 讀不到集合就當作沒有
            }
            return list;
        }

        private static void Walk(FolderItem folder, List<string> path, List<SetInfo> into)
        {
            foreach (SavedItem si in folder.Children)
            {
                FolderItem f = si as FolderItem;
                if (f != null)
                {
                    List<string> sub = new List<string>(path);
                    sub.Add(si.DisplayName ?? "");
                    Walk(f, sub, into);
                    continue;
                }
                SelectionSet s = si as SelectionSet;
                if (s == null) continue;
                SetInfo info = new SetInfo();
                info.Name = si.DisplayName;
                info.Folder = new List<string>(path);
                info.Set = s;
                try { info.IsSearch = s.HasSearch; } catch (Exception) { }
                into.Add(info);
            }
        }

        /// <summary>集合的成員（搜尋集會在目前文件上重新搜尋一次）。</summary>
        public static List<ModelItem> Members(Document doc, SetInfo info)
        {
            List<ModelItem> list = new List<ModelItem>();
            SelectionSet s = info.Set;
            // 選集的成員屬性名稱各版不同（實機 2023 沒有 HasExplicitItems／ExplicitItems），用反射依序嘗試，
            // 不寫死成員名稱，任何版本都能編譯：GetSelectedItems(Document) → GetSelectedItems() → ExplicitModelItems → ExplicitItems → 搜尋
            System.Collections.IEnumerable items = null;
            items = CallItems(s, "GetSelectedItems", new object[] { doc });
            if (items == null) items = CallItems(s, "GetSelectedItems", new object[0]);
            if (items == null && FlagTrue(s, "HasExplicitModelItems")) items = PropItems(s, "ExplicitModelItems");
            if (items == null && FlagTrue(s, "HasExplicitItems")) items = PropItems(s, "ExplicitItems");
            if (items == null && s.HasSearch) items = s.Search.FindAll(doc, false);
            if (items == null) return list;
            foreach (object o in items)
            {
                ModelItem m = o as ModelItem;
                if (m != null) list.Add(m);
            }
            return list;
        }

        private static System.Collections.IEnumerable CallItems(object target, string name, object[] args)
        {
            try
            {
                Type[] types = new Type[args.Length];
                for (int i = 0; i < args.Length; i++) types[i] = args[i].GetType();
                System.Reflection.MethodInfo mi = target.GetType().GetMethod(name, types);
                if (mi == null) return null;
                return mi.Invoke(target, args) as System.Collections.IEnumerable;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static System.Collections.IEnumerable PropItems(object target, string name)
        {
            try
            {
                System.Reflection.PropertyInfo pi = target.GetType().GetProperty(name);
                return pi == null ? null : pi.GetValue(target, null) as System.Collections.IEnumerable;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool FlagTrue(object target, string name)
        {
            try
            {
                System.Reflection.PropertyInfo pi = target.GetType().GetProperty(name);
                return pi != null && (bool)pi.GetValue(target, null);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 把集合成員對到匯出物件：
        ///   成員本身是模型樹節點（匯出物件或其上層）→ 該節點底下所有匯出物件；
        ///   否則（成員是匯出物件底下的幾何子節點）→ 往上找最近的匯出物件。
        /// </summary>
        public static SetRecord Resolve(Document doc, SetInfo info, TreeBuilder tree)
        {
            SetRecord rec = new SetRecord();
            rec.Name = info.Name;
            rec.Folder = info.Folder;
            rec.IsSearch = info.IsSearch;
            HashSet<int> seen = new HashSet<int>();
            List<int> tmp = new List<int>();
            try
            {
                foreach (ModelItem m in Members(doc, info))
                {
                    int node;
                    tmp.Clear();
                    if (tree.TryGetNode(m, out node))
                    {
                        tree.CollectItems(node, tmp);
                    }
                    else
                    {
                        ModelItem cur = m.Parent;
                        int depth = 0;
                        while (cur != null && depth++ < 2000)
                        {
                            if (tree.TryGetNode(cur, out node))
                            {
                                if (tree.Nodes[node].ItemIndex >= 0) tmp.Add(tree.Nodes[node].ItemIndex);
                                break;
                            }
                            cur = cur.Parent;
                        }
                    }
                    if (tmp.Count == 0) rec.Unmatched++;
                    foreach (int i in tmp) if (seen.Add(i)) rec.Items.Add(i);
                }
            }
            catch (Exception ex)
            {
                rec.Error = ex.Message;
            }
            rec.Items.Sort();
            return rec;
        }

        public static void Write(JsonWriter j, List<SetRecord> sets)
        {
            j.Name("selectionSets");
            j.BeginArray(false);
            foreach (SetRecord s in sets)
            {
                j.BeginObject(true);
                j.Property("name", s.Name);
                j.Name("folder");
                j.BeginArray(true);
                foreach (string f in s.Folder) j.String(f);
                j.EndArray();
                j.Property("type", s.IsSearch ? "search" : "selection");
                if (s.Unmatched > 0) j.Property("unmatched", s.Unmatched);
                if (s.Error != null) j.Property("error", s.Error);
                j.Name("items");
                j.BeginArray(true);
                foreach (int i in s.Items) j.Int(i);
                j.EndArray();
                j.EndObject();
            }
            j.EndArray();
        }
    }
}
