// summary.csv 輸出：UTF-8 含 BOM（Excel 直接開啟不亂碼）。
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NavisPropertyExport
{
    internal static class CsvWriter
    {
        public static void Write(string path, IList<SummaryEntry> entries)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (StreamWriter w = new StreamWriter(fs, new UTF8Encoding(true)))
            {
                w.Write("類別名稱,類別內部名稱,屬性名稱,屬性內部名稱,出現次數,範例值1,範例值2,範例值3\r\n");
                for (int i = 0; i < entries.Count; i++)
                {
                    SummaryEntry e = entries[i];
                    List<string> cols = new List<string>();
                    cols.Add(e.CategoryDisplayName);
                    cols.Add(e.CategoryName);
                    cols.Add(e.PropertyDisplayName);
                    cols.Add(e.PropertyName);
                    cols.Add(e.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    for (int s = 0; s < 3; s++) cols.Add(s < e.Samples.Count ? e.Samples[s] : "");

                    for (int k = 0; k < cols.Count; k++)
                    {
                        if (k > 0) w.Write(',');
                        w.Write(Escape(cols[k]));
                    }
                    w.Write("\r\n");
                }
            }
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";

            // 避免 Excel 把文字當公式執行（=、@ 開頭；+/- 後面不是數字時也算）
            char f = s[0];
            bool risky = f == '=' || f == '@' || f == '\t' || f == '\r';
            if (!risky && (f == '+' || f == '-') && s.Length > 1)
            {
                char n = s[1];
                risky = !(char.IsDigit(n) || n == '.');
            }
            if (risky) s = "'" + s;

            if (s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
            {
                s = "\"" + s.Replace("\"", "\"\"") + "\"";
            }
            return s;
        }
    }
}
