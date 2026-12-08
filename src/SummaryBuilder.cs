// 累計「類別 + 屬性」的出現次數與前 3 個範例值，供 summary.csv 使用。
// 分組鍵使用內部名稱（不受語系影響），顯示名稱取第一次看到的值。
using System.Collections.Generic;

namespace NavisPropertyExport
{
    internal sealed class SummaryEntry
    {
        public string CategoryDisplayName;
        public string CategoryName;
        public string PropertyDisplayName;
        public string PropertyName;
        public int Count;
        public List<string> Samples = new List<string>();
    }

    internal sealed class SummaryBuilder
    {
        private const int MaxSamples = 3;
        private const char KeySep = '\u0001';

        private readonly Dictionary<string, SummaryEntry> _map = new Dictionary<string, SummaryEntry>();
        private readonly List<SummaryEntry> _entries = new List<SummaryEntry>();
        private readonly HashSet<string> _categories = new HashSet<string>();

        public IList<SummaryEntry> Entries { get { return _entries; } }

        /// <summary>出現過的屬性類別數（以內部名稱去重，含沒有屬性的類別）。</summary>
        public int CategoryCount { get { return _categories.Count; } }

        public void Add(ItemRecord item)
        {
            for (int c = 0; c < item.Categories.Count; c++)
            {
                CategoryRecord cat = item.Categories[c];
                string catKey = cat.Name ?? "";
                _categories.Add(catKey);

                for (int p = 0; p < cat.Properties.Count; p++)
                {
                    PropertyRecord prop = cat.Properties[p];
                    string key = catKey + KeySep + (prop.Name ?? "");
                    SummaryEntry e;
                    if (!_map.TryGetValue(key, out e))
                    {
                        e = new SummaryEntry();
                        e.CategoryDisplayName = cat.DisplayName;
                        e.CategoryName = cat.Name;
                        e.PropertyDisplayName = prop.DisplayName;
                        e.PropertyName = prop.Name;
                        _map[key] = e;
                        _entries.Add(e);
                    }
                    e.Count++;

                    string v = prop.DisplayValue;
                    if (e.Samples.Count < MaxSamples && !string.IsNullOrEmpty(v) && !e.Samples.Contains(v))
                    {
                        e.Samples.Add(v);
                    }
                }
            }
        }
    }
}
