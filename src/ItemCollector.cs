// 把目前選取轉成要匯出的 ModelItem 清單。唯讀，不修改模型。
using System.Collections.Generic;
using Autodesk.Navisworks.Api;

namespace NavisPropertyExport
{
    internal static class ItemCollector
    {
        public static List<ModelItem> Collect(IEnumerable<ModelItem> selected, bool includeDescendants)
        {
            List<ModelItem> result = new List<ModelItem>();

            // 【不確定】ModelItem 是否覆寫 Equals/GetHashCode（以底層節點比較）。
            // 若沒有，同時選取父子節點並勾選「含子物件」時，同一物件可能重複出現；
            // 不影響正確性，只會讓匯出筆數偏多。請在公司電腦用「選父節點 + 子節點」測試。
            HashSet<ModelItem> seen = new HashSet<ModelItem>();

            foreach (ModelItem root in selected)
            {
                if (root == null) continue;

                if (!includeDescendants)
                {
                    if (seen.Add(root)) result.Add(root);
                    continue;
                }

                // DescendantsAndSelf：自己 + 所有子孫（深度優先），型別為 ModelItemEnumerableCollection
                foreach (ModelItem m in root.DescendantsAndSelf)
                {
                    if (seen.Add(m)) result.Add(m);
                }
            }
            return result;
        }
    }
}
