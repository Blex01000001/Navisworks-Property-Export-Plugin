// 兩個簡單的 WinForms 視窗，全部用程式碼建立（沒有設計器檔案）。
// 注意：這個檔案刻意不引用 Autodesk.Navisworks.Api，避免 Application 名稱衝突。
using System;
using System.Drawing;
using System.Windows.Forms;

namespace NavisPropertyExport
{
    /// <summary>匯出選項：只匯出選取 / 包含所有子物件。</summary>
    internal sealed class OptionsForm : Form
    {
        private readonly RadioButton _selectedOnly;
        private readonly RadioButton _withDescendants;
        private readonly CheckBox _onlySp3d;
        private readonly CheckBox _skipBuiltIn;
        private readonly CheckBox _exportMeshes;

        public OptionsForm(int selectedCount)
        {
            Text = "匯出屬性";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(380, 262);

            Label info = new Label();
            info.Text = "目前選取 " + selectedCount + " 個物件。請選擇匯出範圍：";
            info.AutoSize = false;
            info.SetBounds(16, 14, 350, 20);
            Controls.Add(info);

            _selectedOnly = new RadioButton();
            _selectedOnly.Text = "只匯出選取的物件";
            _selectedOnly.Checked = true;
            _selectedOnly.SetBounds(28, 42, 330, 22);
            Controls.Add(_selectedOnly);

            _withDescendants = new RadioButton();
            _withDescendants.Text = "包含所有子物件";
            _withDescendants.SetBounds(28, 68, 330, 22);
            Controls.Add(_withDescendants);

            _onlySp3d = new CheckBox();
            _onlySp3d.Text = "只匯出有 SP3D 屬性的節點（略過純幾何葉節點）";
            _onlySp3d.Checked = true;
            _onlySp3d.SetBounds(16, 104, 350, 22);
            Controls.Add(_onlySp3d);

            _skipBuiltIn = new CheckBox();
            _skipBuiltIn.Text = "略過材料、幾何旗標、TimeLiner 類別";
            _skipBuiltIn.Checked = true;
            _skipBuiltIn.SetBounds(16, 130, 350, 22);
            Controls.Add(_skipBuiltIn);

            _exportMeshes = new CheckBox();
            _exportMeshes.Text = "同時匯出網格（meshes.bin，檔案較大、較慢）";
            _exportMeshes.Checked = false;
            _exportMeshes.SetBounds(16, 162, 350, 22);
            Controls.Add(_exportMeshes);

            Label meshNote = new Label();
            meshNote.Text = "網頁檢視器可用真實形狀取代推測的形狀。只處理有幾何的選取物件。";
            meshNote.AutoSize = false;
            meshNote.SetBounds(36, 186, 330, 32);
            Controls.Add(meshNote);

            Button ok = new Button();
            ok.Text = "下一步";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(196, 222, 80, 28);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(286, 222, 80, 28);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        public bool IncludeDescendants { get { return _withDescendants.Checked; } }
        public bool OnlySp3dNodes { get { return _onlySp3d.Checked; } }
        public bool SkipBuiltInCategories { get { return _skipBuiltIn.Checked; } }
        public bool ExportMeshes { get { return _exportMeshes.Checked; } }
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
