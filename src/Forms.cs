// 兩個簡單的 WinForms 視窗，全部用程式碼建立（沒有設計器檔案）。
// 注意：這個檔案刻意不引用 Autodesk.Navisworks.Api，避免 Application 名稱衝突。
using System;
using System.Drawing;
using System.Windows.Forms;

namespace NavisPropertyExport
{
    /// <summary>匯出選項：範圍來源（目前選取或某個選集）、只匯出選取 / 包含所有子物件、網格、選集清單。</summary>
    internal sealed class OptionsForm : Form
    {
        private readonly ComboBox _scope;
        private readonly RadioButton _selectedOnly;
        private readonly RadioButton _withDescendants;
        private readonly CheckBox _onlySp3d;
        private readonly CheckBox _skipBuiltIn;
        private readonly CheckBox _exportMeshes;
        private readonly CheckBox _exportSets;
        private readonly int _selectedCount;

        /// <param name="setLabels">文件裡的選集／搜尋集（資料夾 / 名稱）；可為空清單。</param>
        public OptionsForm(int selectedCount, string[] setLabels)
        {
            _selectedCount = selectedCount;
            Text = "匯出屬性";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(400, 340);

            Label info = new Label();
            info.Text = "匯出範圍：";
            info.AutoSize = false;
            info.SetBounds(16, 14, 80, 20);
            Controls.Add(info);

            // 範圍來源：目前選取，或只匯出某個選集／搜尋集的成員（大廠區檔案會小很多）
            _scope = new ComboBox();
            _scope.DropDownStyle = ComboBoxStyle.DropDownList;
            _scope.SetBounds(96, 11, 288, 22);
            _scope.Items.Add("目前選取（" + selectedCount + " 個物件）");
            for (int i = 0; i < setLabels.Length; i++) _scope.Items.Add("選集：" + setLabels[i]);
            _scope.SelectedIndex = selectedCount > 0 || setLabels.Length == 0 ? 0 : 1;
            Controls.Add(_scope);

            _selectedOnly = new RadioButton();
            _selectedOnly.Text = "只匯出範圍內的物件";
            _selectedOnly.Checked = true;
            _selectedOnly.SetBounds(28, 42, 340, 22);
            Controls.Add(_selectedOnly);

            _withDescendants = new RadioButton();
            _withDescendants.Text = "包含所有子物件";
            _withDescendants.SetBounds(28, 68, 340, 22);
            Controls.Add(_withDescendants);

            _onlySp3d = new CheckBox();
            _onlySp3d.Text = "只匯出有 SP3D 屬性的節點（略過純幾何葉節點）";
            _onlySp3d.Checked = true;
            _onlySp3d.SetBounds(16, 104, 370, 22);
            Controls.Add(_onlySp3d);

            _skipBuiltIn = new CheckBox();
            _skipBuiltIn.Text = "略過材料、幾何旗標、TimeLiner 類別";
            _skipBuiltIn.Checked = true;
            _skipBuiltIn.SetBounds(16, 130, 370, 22);
            Controls.Add(_skipBuiltIn);

            _exportMeshes = new CheckBox();
            _exportMeshes.Text = "同時匯出網格（meshes.bin，檔案較大、較慢）";
            _exportMeshes.Checked = false;
            _exportMeshes.SetBounds(16, 162, 370, 22);
            Controls.Add(_exportMeshes);

            Label meshNote = new Label();
            meshNote.Text = "網頁檢視器可用真實形狀取代推測的形狀。只處理有幾何的物件。";
            meshNote.AutoSize = false;
            meshNote.SetBounds(36, 186, 350, 32);
            Controls.Add(meshNote);

            _exportSets = new CheckBox();
            _exportSets.Text = "同時匯出選集與搜尋集的成員（共 " + setLabels.Length + " 個）";
            _exportSets.Checked = setLabels.Length > 0;
            _exportSets.Enabled = setLabels.Length > 0;
            _exportSets.SetBounds(16, 222, 370, 22);
            Controls.Add(_exportSets);

            Label setNote = new Label();
            setNote.Text = "檢視器可用集合篩選、顯示，並批次調整管徑與保溫厚度。只記錄範圍內的物件。";
            setNote.AutoSize = false;
            setNote.SetBounds(36, 246, 350, 32);
            Controls.Add(setNote);

            Button ok = new Button();
            ok.Text = "下一步";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(216, 298, 80, 28);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(306, 298, 80, 28);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;

            // 目前沒有選取時，不能選「目前選取」
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (DialogResult == DialogResult.OK && _scope.SelectedIndex == 0 && _selectedCount == 0)
                {
                    MessageBox.Show("目前沒有選取任何物件，請選一個選集，或先在模型中選取。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    e.Cancel = true;
                    DialogResult = DialogResult.None;
                }
            };
        }

        /// <summary>選了哪個選集（SetReader.List 的編號）；-1＝目前選取。</summary>
        public int ScopeSetIndex { get { return _scope.SelectedIndex - 1; } }
        public bool IncludeDescendants { get { return _withDescendants.Checked; } }
        public bool OnlySp3dNodes { get { return _onlySp3d.Checked; } }
        public bool SkipBuiltInCategories { get { return _skipBuiltIn.Checked; } }
        public bool ExportMeshes { get { return _exportMeshes.Checked; } }
        public bool ExportSets { get { return _exportSets.Checked; } }
    }

    /// <summary>
    /// 進度視窗（非強制回應）。匯出迴圈定期呼叫 Update()，
    /// 內部用 DoEvents 讓「取消」按鈕可以被處理。
    /// </summary>
    internal sealed class ProgressForm : Form
    {
        private readonly Label _label;
        private readonly ProgressBar _bar;
        private bool _cancelRequested;

        public ProgressForm()
        {
            Text = "匯出屬性";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ControlBox = false;          // 只能用「取消」按鈕結束
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(380, 110);

            _label = new Label();
            _label.AutoSize = false;
            _label.SetBounds(16, 14, 350, 20);
            _label.Text = "準備中…";
            Controls.Add(_label);

            _bar = new ProgressBar();
            _bar.SetBounds(16, 40, 350, 20);
            Controls.Add(_bar);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(286, 70, 80, 28);
            cancel.Click += delegate
            {
                _cancelRequested = true;
                _label.Text = "正在取消…";
            };
            Controls.Add(cancel);
        }

        public bool CancelRequested { get { return _cancelRequested; } }

        public void SetMessage(string text)
        {
            _label.Text = text;
            System.Windows.Forms.Application.DoEvents();
        }

        public void ReportProgress(int done, int total)
        {
            if (_cancelRequested) return;
            _bar.Maximum = total > 0 ? total : 1;
            _bar.Value = Math.Min(done, _bar.Maximum);
            _label.Text = "已處理 " + done + " / " + total + " 個物件";
            System.Windows.Forms.Application.DoEvents();
        }
    }
}
