using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About CatBed";
        Icon = IconHelper.LoadAppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Width = 640;
        Height = 360;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(12)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var image = new PictureBox
        {
            SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Fill,
            Image = LoadAboutImage()
        };

        var title = new Label
        {
            Text = "CatBed",
            Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
            AutoSize = true
        };

        var version = new Label
        {
            Text = $"Version {GetVersion()}",
            AutoSize = true
        };

        var description = new Label
        {
            Text = "Disables the built-in keyboard and touchpad when external Bluetooth devices are connected.",
            AutoSize = true,
            MaximumSize = new Size(300, 0)
        };

        var textPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        textPanel.Controls.Add(title);
        textPanel.Controls.Add(version);
        textPanel.Controls.Add(description);

        panel.Controls.Add(image, 0, 0);
        panel.SetRowSpan(image, 2);
        panel.Controls.Add(textPanel, 1, 0);

        var buttonPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Bottom,
            Padding = new Padding(12),
            AutoSize = true
        };
        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(90, 0) };
        buttonPanel.Controls.Add(okButton);

        Controls.Add(panel);
        Controls.Add(buttonPanel);
    }

    private static Image LoadAboutImage()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "catbed.png");
            if (File.Exists(path))
            {
                return Image.FromFile(path);
            }
        }
        catch
        {
        }

        return SystemIcons.Application.ToBitmap();
    }

    private static string GetVersion()
    {
        var asm = Assembly.GetExecutingAssembly();
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        if (info != null && !string.IsNullOrWhiteSpace(info.InformationalVersion))
        {
            return info.InformationalVersion;
        }

        return asm.GetName().Version?.ToString() ?? "1.0.0";
    }
}
