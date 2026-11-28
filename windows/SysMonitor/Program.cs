ApplicationConfiguration.Initialize();
using var icon = new NotifyIcon { Visible = true, Icon = SystemIcons.Application };
Application.Run(new Form { Text = "系統資源監控" });
