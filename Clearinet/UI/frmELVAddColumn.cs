using System.Linq;
using System.Windows.Forms;

namespace Clearinet
{
    public partial class frmELVAddColumn : Form
    {
        AutoCompleteStringCollection acscRequestHeaderNames = new AutoCompleteStringCollection();
        AutoCompleteStringCollection acscResponseHeaderNames = new AutoCompleteStringCollection();
        AutoCompleteStringCollection acscExchangeFlags = new AutoCompleteStringCollection();

        ComboBox cbxNamedFields;

        public frmELVAddColumn()
        {
            InitializeComponent();
            Win32UI.SetCueText(txtName, "flag or header name");
            Win32UI.SetCueText(txtTitle, "title of the column");


            // TODO: =================== put this in the designer ==================

            txtName.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            txtName.AutoCompleteSource = AutoCompleteSource.CustomSource;

            cbxNamedFields = new ComboBox();
            cbxNamedFields.DropDownStyle = ComboBoxStyle.DropDownList;
            cbxNamedFields.Location = txtName.Location;
            cbxNamedFields.Size = txtName.Size;
            cbxNamedFields.Font = txtName.Font;
            cbxNamedFields.Anchor = (AnchorStyles.Right | AnchorStyles.Left | AnchorStyles.Top);
            cbxNamedFields.SelectedIndexChanged += (s, ev) =>
            {
                txtName.Text = cbxNamedFields.SelectedItem?.ToString() ?? string.Empty;
                if (!txtTitle.Text.HasText()) txtTitle.Text = txtName.Text;
            };
            cbxNamedFields.Visible = false;
            cbxNamedFields.TabIndex = txtName.TabIndex;
            this.Controls.Add(cbxNamedFields);
            // /end TODO: =================== put this in the designer ==================


            var sPopularRequestHeaders = CApp.Prefs.GetStringPref("lists.common_request_headers", DEFAULTS.sPopularRequestHeaders);
            var sPopularResponseHeaders = CApp.Prefs.GetStringPref("lists.common_response_headers", DEFAULTS.sPopularResponseHeaders);
            var sPopularExchangeFlags = CApp.Prefs.GetStringPref("lists.common_exchange_flags", DEFAULTS.sPopularExchangeFlags);
            acscRequestHeaderNames.AddRange(sPopularRequestHeaders.Split(new char[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            acscResponseHeaderNames.AddRange(sPopularResponseHeaders.Split(new char[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            acscExchangeFlags.AddRange(sPopularExchangeFlags.Split(new char[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));

            if (CONFIG.isDarkMode) ThemeManager.ApplyDarkMode(this);
        }

        private void frmELVAddColumn_Shown(object sender, System.EventArgs e)
        {
            cbxSource.SelectedIndex = 0;
            cbxSource.Focus();
        }

        private void lnkHelp_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Utilities.LaunchHyperlink(CONFIG.GetURL("HelpColumns"));
        }

        private void btnAdd_Click(object sender, System.EventArgs e)
        {
            string sSource;
            switch (cbxSource.SelectedIndex)
            {
                case 0:
                    sSource = "@request.";
                    break;
                case 1:
                    sSource = "@response.";
                    break;
                case 2:
                    // Exchange flags don't have a prefix, just the name of the flag.
                    sSource = string.Empty;
                    break;
                case 3:
                    sSource = "@timers.";
                    break;
                case 4:
                    sSource = "@calc.";
                    break;
                default:
                    sSource = string.Empty;
                    break;
            }

            sSource += txtName.Text.Trim();

            var col = CApp.UI.lvExchanges.AddUserColumn(txtTitle.Text, (int)udWidth.Value, sSource);
            col.DisplayIndex = 1;  // put it right after the id column
            txtName.Text = txtTitle.Text = string.Empty;
            cbxNamedFields.SelectedItem = null;
            txtName.Focus();
            udWidth.Value = 60;
        }

        private void txtName_TextChanged(object sender, System.EventArgs e)
        {
            btnAdd.Enabled = !string.IsNullOrWhiteSpace(txtName.Text.RemoveAllWhitespace()) && !string.IsNullOrWhiteSpace(txtTitle.Text.Trim());
        }

        private void txtTitle_TextChanged(object sender, System.EventArgs e)
        {
            btnAdd.Enabled = !string.IsNullOrWhiteSpace(txtName.Text.RemoveAllWhitespace()) && !string.IsNullOrWhiteSpace(txtTitle.Text.Trim());
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                this.Close();
                return true;
            }

            // Allow the user to Enter,Enter,Enter through this screen.
            if (keyData == Keys.Enter)
            {
                if (this.ActiveControl.GetType() == typeof(ComboBox) ||
                    this.ActiveControl.GetType() == typeof(NumericUpDown) ||
                    this.ActiveControl.GetType() == typeof(TextBox))
                {
                    do
                    {
                        ActiveControl = GetNextControl(this.ActiveControl, true);
                    }
                    while (!ActiveControl.Visible || typeof(Label) == ActiveControl.GetType());
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void txtName_Validating(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!txtTitle.Text.HasText()) txtTitle.Text = txtName.Text.Trim();
            txtName.Text = txtName.Text.RemoveAllWhitespace();
        }

        private void cbxSource_SelectedIndexChanged(object sender, System.EventArgs e)
        {
            switch (cbxSource.SelectedIndex)
            {
                case 0:
                    txtName.AutoCompleteCustomSource = acscRequestHeaderNames;

                    txtName.Visible = true; cbxNamedFields.Visible = !txtName.Visible;
                    break;
                case 1:
                    txtName.AutoCompleteCustomSource = acscResponseHeaderNames;

                    txtName.Visible = true; cbxNamedFields.Visible = !txtName.Visible;
                    break;
                case 2:
                    txtName.AutoCompleteCustomSource = acscExchangeFlags;

                    txtName.Visible = true; cbxNamedFields.Visible = !txtName.Visible;
                    break;
                case 3:  // show dropdownlist of timers
                    cbxNamedFields.Items.Clear();
                    cbxNamedFields.Items.AddRange(ExchangeTimers.TimerGetters.Keys.ToArray<object>());

                    txtName.Visible = false; cbxNamedFields.Visible = !txtName.Visible;
                    break;
                case 4:  // show dropdownlist of calculated values
                    cbxNamedFields.Items.Clear();
                    cbxNamedFields.Items.AddRange(ExchangeCalculators.Funcs.Keys.ToArray<object>());

                    txtName.Visible = false; cbxNamedFields.Visible = !txtName.Visible;
                    break;
            }
        }
    }
}
