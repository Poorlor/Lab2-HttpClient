namespace Npp
{
    internal sealed class LoginForm : Form
    {
        readonly ComboBox server = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox login = new() { Dock = DockStyle.Fill, MaxLength = 80 };
        readonly TextBox password = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true, MaxLength = 120 };
        readonly Button enter = new() { Text = "Войти", AutoSize = true, Width = 96 };
        readonly Button register = new() { Text = "Регистрация", AutoSize = true };
        HttpClient? connection;
        public ApiClient Api { get; private set; } = null!;

        public LoginForm()
        {
            Text = "Подключение к REST API";
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(480, 244);
            MinimumSize = new Size(490, 280);
            MaximizeBox = false;
            server.Items.AddRange(["http://localhost:5251/api/", "https://localhost:7034/api/"]);
            server.SelectedIndex = 0;
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, AutoScroll = true };
            panel.ColumnStyles.Add(new(SizeType.AutoSize));
            panel.ColumnStyles.Add(new(SizeType.Percent, 100));
            foreach (var pair in new (string Name, Control Input)[] { ("Сервер", server), ("Логин", login), ("Пароль", password) })
            {
                panel.Controls.Add(new Label { Text = pair.Name, Anchor = AnchorStyles.Left, AutoSize = true, Margin = new Padding(3,8,12,8) });
                panel.Controls.Add(pair.Input);
            }
            var hint = new Label
            {
                AutoSize = true, Text = "При первом подключении придумайте логин и пароль\r\nот 8 символов и нажмите «Регистрация».",
                Margin = new Padding(3, 10, 0, 8)
            };
            panel.Controls.Add(hint);
            panel.SetColumnSpan(hint, 2);
            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
            buttons.Controls.AddRange([register, enter]);
            panel.Controls.Add(buttons);
            panel.SetColumnSpan(buttons, 2);
            Controls.Add(panel);
            enter.Click += async (_, _) => await Connect(false);
            register.Click += async (_, _) => await Connect(true);
            AcceptButton = enter;
            Shown += (_, _) => login.Focus();
        }

        async Task Connect(bool create)
        {
            if (login.Text.Trim() == "" || password.Text.Length < 8)
            {
                MessageBox.Show(this, "Введите логин и пароль длиной от 8 символов.");
                return;
            }
            enter.Enabled = register.Enabled = server.Enabled = login.Enabled = password.Enabled = false;
            UseWaitCursor = true;
            try
            {
                connection?.Dispose();
                connection = new HttpClient() { BaseAddress = new Uri(server.Text), Timeout = TimeSpan.FromSeconds(30) };
                Api = new ApiClient(connection);
                await Api.Authenticate(login.Text, password.Text, create);
                password.Clear();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ApiClient.Describe(ex), "Подключение", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed)
                {
                    UseWaitCursor = false;
                    enter.Enabled = register.Enabled = server.Enabled = login.Enabled = password.Enabled = true;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) connection?.Dispose();
            base.Dispose(disposing);
        }
    }
}
