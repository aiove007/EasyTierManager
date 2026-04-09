using System;
using System.Diagnostics;
using System.ServiceProcess;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Reflection;
using System.Collections.Generic;
using System.Text;

namespace EasyTierManager
{
    public partial class MainForm : Form
    {
        // 常量定义
        private const string ServiceName = "EasyTierService";
        private const string ExePath = @"bin\easytier-core.exe";
        private const string NssmPath = @"bin\nssm.exe";
        private const string ConfigDirectory = "config";
        private static readonly string ConfigFile = Path.Combine(ConfigDirectory, "EasyTier.ini");
        private const string ServerConfigKey = "Server";
        private const string NameConfigKey = "Name";
        private const string CodeConfigKey = "Code";
        // 默认值定义
        private const string DefaultServerAddress = "api.xxxxxx.cn";
        private const string DefaultServerName = "xxxxxxxx";
        private const string DefaultCode = "";

        // 控件声明（已删除txtCode编码输入框）
        private TextBox txtStoreName;
        private Label lblStatus;
        private Button btnInstallUninstall;
        private Button btnToggleService;
        private PictureBox statusIcon;
        private PictureBox titleIcon;
        private Label lblDisplayStoreName;
        private Button btnCopyStoreName;
        private Label lblDisplayCode; // 编码显示标签保留

        // 存储当前配置
        private string currentServerName = DefaultServerName;
        private string currentStoreName = "";
        private string currentServerAddress = DefaultServerAddress;
        private string currentCode = DefaultCode;

        public MainForm()
        {
            InitializeComponent();
            SetApplicationIcon();
            EnsureConfigDirectoryExists();
            LoadConfig();
            CheckServiceStatus();
            this.DoubleBuffered = true;
        }

        // 确保配置目录存在
        private void EnsureConfigDirectoryExists()
        {
            try
            {
                if (!Directory.Exists(ConfigDirectory))
                {
                    Directory.CreateDirectory(ConfigDirectory);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("创建配置目录失败: " + ex.Message);
            }
        }

        // 自定义 IsNullOrWhiteSpace 方法
        private bool IsNullOrWhiteSpace(string value)
        {
            if (value == null) return true;
            for (int i = 0; i < value.Length; i++)
            {
                if (!char.IsWhiteSpace(value[i])) return false;
            }
            return true;
        }

        // 加载配置
        private void LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigFile))
                {
                    var lines = File.ReadAllLines(ConfigFile);
                    foreach (var line in lines)
                    {
                        var trimmedLine = line.Trim();
                        // 处理Name配置
                        if (trimmedLine.StartsWith(NameConfigKey + "="))
                        {
                            string configValue = trimmedLine.Substring(NameConfigKey.Length + 1).Trim();
                            currentServerName = !IsNullOrWhiteSpace(configValue)
                                ? configValue
                                : DefaultServerName;
                        }
                        // 处理Storename配置
                        else if (trimmedLine.StartsWith("Storename="))
                        {
                            currentStoreName = trimmedLine.Substring(10).Trim();
                        }
                        // 处理Server配置
                        else if (trimmedLine.StartsWith(ServerConfigKey + "="))
                        {
                            string configValue = trimmedLine.Substring(ServerConfigKey.Length + 1).Trim();
                            currentServerAddress = !IsNullOrWhiteSpace(configValue)
                                ? configValue
                                : DefaultServerAddress;
                        }
                        // 处理Code配置
                        else if (trimmedLine.StartsWith(CodeConfigKey + "="))
                        {
                            string configValue = trimmedLine.Substring(CodeConfigKey.Length + 1).Trim();
                            currentCode = !IsNullOrWhiteSpace(configValue)
                                ? configValue
                                : DefaultCode;
                        }
                    }
                    UpdateDisplay();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("加载配置失败: " + ex.Message);
                // 异常时重置为默认值
                currentServerName = DefaultServerName;
                currentServerAddress = DefaultServerAddress;
                currentCode = DefaultCode;
            }
        }

        // 保存配置
        private void SaveConfig()
        {
            try
            {
                EnsureConfigDirectoryExists();
                List<string> updatedLines = new List<string>();
                bool nameUpdated = false;
                bool serverUpdated = false;
                bool storenameUpdated = false;
                bool codeUpdated = false;

                if (File.Exists(ConfigFile))
                {
                    var originalLines = File.ReadAllLines(ConfigFile);
                    foreach (var line in originalLines)
                    {
                        var trimmedLine = line.Trim();

                        if (trimmedLine.StartsWith(NameConfigKey + "="))
                        {
                            UpdateConfigLinePreserveEmpty(line, updatedLines, NameConfigKey, currentServerName, DefaultServerName);
                            nameUpdated = true;
                        }
                        else if (trimmedLine.StartsWith(ServerConfigKey + "="))
                        {
                            UpdateConfigLinePreserveEmpty(line, updatedLines, ServerConfigKey, currentServerAddress, DefaultServerAddress);
                            serverUpdated = true;
                        }
                        else if (trimmedLine.StartsWith("Storename="))
                        {
                            int storenameIndex = line.IndexOf("Storename=");
                            if (storenameIndex != -1)
                            {
                                string prefix = line.Substring(0, storenameIndex + "Storename=".Length);
                                updatedLines.Add(prefix + currentStoreName);
                                storenameUpdated = true;
                            }
                            else
                            {
                                updatedLines.Add(line);
                            }
                        }
                        else if (trimmedLine.StartsWith(CodeConfigKey + "="))
                        {
                            UpdateConfigLinePreserveEmpty(line, updatedLines, CodeConfigKey, currentCode, DefaultCode);
                            codeUpdated = true;
                        }
                        else
                        {
                            updatedLines.Add(line);
                        }
                    }
                }

                if (!nameUpdated)
                {
                    updatedLines.Add(NameConfigKey + "=");
                }
                if (!serverUpdated)
                {
                    updatedLines.Add(ServerConfigKey + "=");
                }
                if (!storenameUpdated)
                {
                    updatedLines.Add("Storename=" + currentStoreName);
                }
                if (!codeUpdated)
                {
                    updatedLines.Add(CodeConfigKey + "=" + currentCode);
                }

                File.WriteAllLines(ConfigFile, updatedLines.ToArray());
            }
            catch (Exception ex)
            {
                Debug.WriteLine("保存配置失败: " + ex.Message);
            }
        }

        // 配置行更新方法
        private void UpdateConfigLinePreserveEmpty(string originalLine, List<string> updatedLines,
                                                string configKey, string currentValue, string defaultValue)
        {
            int keyIndex = originalLine.IndexOf(configKey + "=");
            if (keyIndex != -1)
            {
                string prefix = originalLine.Substring(0, keyIndex + configKey.Length + 1);

                if (currentValue == defaultValue)
                {
                    updatedLines.Add(prefix);
                }
                else
                {
                    updatedLines.Add(prefix + currentValue);
                }
            }
            else
            {
                updatedLines.Add(originalLine);
            }
        }

        // 删除配置文件
        private void DeleteConfig()
        {
            try
            {
                if (File.Exists(ConfigFile))
                {
                    File.Delete(ConfigFile);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("删除配置文件失败: " + ex.Message);
            }
        }

        // 设置应用程序图标
        private void SetApplicationIcon()
        {
            try
            {
                this.Icon = LoadEmbeddedIcon("EasyTier.EasyTierManager.easytier.ico");
                titleIcon.Image = LoadEmbeddedImage("EasyTier.EasyTierManager.easytier.ico");
            }
            catch (Exception ex)
            {
                Debug.WriteLine("加载嵌入式图标失败: " + ex.Message);
                this.Icon = CreateDefaultIcon();
                titleIcon.Image = CreateIconImage();
            }
        }

        // 从嵌入式资源加载图标
        private Icon LoadEmbeddedIcon(string resourceName)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string[] resources = assembly.GetManifestResourceNames();
            if (Array.IndexOf(resources, resourceName) == -1)
                throw new FileNotFoundException("嵌入式资源 '" + resourceName + "' 未找到");

            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new FileNotFoundException("无法加载嵌入式资源 '" + resourceName + "'");
                return new Icon(stream);
            }
        }

        // 从嵌入式资源加载图像
        private Image LoadEmbeddedImage(string resourceName)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string[] resources = assembly.GetManifestResourceNames();
            if (Array.IndexOf(resources, resourceName) == -1)
                throw new FileNotFoundException("嵌入式资源 '" + resourceName + "' 未找到");

            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new FileNotFoundException("无法加载嵌入式资源 '" + resourceName + "'");
                return Image.FromStream(stream);
            }
        }

        // 创建默认应用程序图标
        private Icon CreateDefaultIcon()
        {
            try
            {
                using (Bitmap bitmap = new Bitmap(48, 48))
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);
                        g.FillEllipse(new SolidBrush(Color.FromArgb(13, 71, 161)), 0, 0, 48, 48);

                        using (Pen pen = new Pen(Color.White, 3))
                        {
                            g.DrawEllipse(pen, 10, 10, 28, 28);
                            g.DrawLine(pen, 24, 4, 24, 14);
                            g.DrawLine(pen, 24, 34, 24, 44);
                            g.DrawLine(pen, 4, 24, 14, 24);
                            g.DrawLine(pen, 34, 24, 44, 24);
                            g.DrawEllipse(pen, 16, 16, 16, 16);
                        }
                    }
                    IntPtr hIcon = bitmap.GetHicon();
                    return Icon.FromHandle(hIcon);
                }
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        // 初始化界面组件（已删除编码输入框）
        private void InitializeComponent()
        {
            // 窗体设置
            this.Text = "EasyTier 组网工具";
            this.Size = new Size(320, 440);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(240, 245, 249);
            this.Padding = new Padding(15);

            // 主容器面板
            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10, 10, 10, 10),
                BorderStyle = BorderStyle.None
            };
            this.Controls.Add(mainPanel);

            // ==================== 操作按钮区域 ====================
            var buttonPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 0, 0)
            };
            mainPanel.Controls.Add(buttonPanel);

            var buttonsTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 50,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            buttonsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttonsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttonPanel.Controls.Add(buttonsTable);

            btnInstallUninstall = CreateButton("安装服务", 120, 40);
            btnInstallUninstall.Click += new EventHandler(BtnInstallUninstall_Click);
            btnInstallUninstall.Margin = new Padding(5, 0, 5, 0);
            buttonsTable.Controls.Add(btnInstallUninstall, 0, 0);

            btnToggleService = CreateButton("启动服务", 120, 40);
            btnToggleService.Enabled = false;
            btnToggleService.Click += new EventHandler(BtnToggleService_Click);
            btnToggleService.Margin = new Padding(5, 0, 5, 0);
            buttonsTable.Controls.Add(btnToggleService, 1, 0);

            // ==================== 门店名称输入区域 ====================
            var storePanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.Transparent
            };
            mainPanel.Controls.Add(storePanel);

            var lblStoreName = new Label
            {
                Text = "名称:",
                Font = new Font("Microsoft YaHei", 13, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 80, 80),
                AutoSize = true,
                Location = new Point(0, 30)
            };
            storePanel.Controls.Add(lblStoreName);

            txtStoreName = new TextBox
            {
                Font = new Font("Microsoft YaHei", 13, FontStyle.Regular),
                Size = new Size(175, 36),
                Location = new Point(60, 27),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White
            };
            txtStoreName.KeyDown += new KeyEventHandler(txtStoreName_KeyDown);
            storePanel.Controls.Add(txtStoreName);

            // ==================== 显示信息区域 ====================
            var displayPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 90,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 5, 0, 0)
            };
            mainPanel.Controls.Add(displayPanel);

            // 名称显示标签
            lblDisplayStoreName = new Label
            {
                Text = "名称: ",
                Font = new Font("Microsoft YaHei", 12, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(400, 50),
                Location = new Point(40, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };
            displayPanel.Controls.Add(lblDisplayStoreName);

            // 编码显示标签
            lblDisplayCode = new Label
            {
                Text = "编码: ",
                Font = new Font("Microsoft YaHei", 12, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(400, 78),
                Location = new Point(40, 20),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };
            displayPanel.Controls.Add(lblDisplayCode);

            // 复制按钮
            btnCopyStoreName = new Button
            {
                Text = "复制",
                Font = new Font("Microsoft YaHei", 8f, FontStyle.Regular),
                Size = new Size(40, 25),
                Location = new Point(0, 46),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = ColorPrimary,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                Visible = true
            };
            btnCopyStoreName.SizeChanged += new EventHandler(btnCopyStoreName_SizeChanged);
            btnCopyStoreName.Click += new EventHandler(btnCopyStoreName_Click);
            displayPanel.Controls.Add(btnCopyStoreName);

            // ==================== 状态区域 ====================
            var statusPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 65,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 3, 0, 0)
            };
            mainPanel.Controls.Add(statusPanel);

            statusIcon = new PictureBox
            {
                Size = new Size(50, 50),
                Location = new Point(0, 14),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            statusPanel.Controls.Add(statusIcon);

            lblStatus = new Label
            {
                Text = "状态: 检测中...",
                Font = new Font("Microsoft YaHei", 13, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(57, 23),
                BackColor = Color.Transparent
            };
            statusPanel.Controls.Add(lblStatus);

            // ==================== 分隔线 ====================
            var separator = new Label
            {
                Dock = DockStyle.Top,
                Height = 1,
                BorderStyle = BorderStyle.Fixed3D,
                Margin = new Padding(0, 8, 0, 8)
            };
            mainPanel.Controls.Add(separator);

            // ==================== 标题区域 ====================
            var titlePanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 5, 0, 0)
            };
            mainPanel.Controls.Add(titlePanel);

            titleIcon = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(40, 40),
                Location = new Point(0, 5)
            };
            titlePanel.Controls.Add(titleIcon);

            var lblTitle = new Label
            {
                Text = "EasyTier 组网工具",
                Font = new Font("Microsoft YaHei", 14, FontStyle.Bold),
                ForeColor = Color.FromArgb(13, 71, 161),
                AutoSize = true,
                Location = new Point(50, 12)
            };
            titlePanel.Controls.Add(lblTitle);

            // ==================== 底部信息 ====================
            var infoPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            mainPanel.Controls.Add(infoPanel);

            var infoLabel = new Label
            {
                Dock = DockStyle.Bottom,
                Text = "© 2025 xxxx信息技术服务有限公司",
                Font = new Font("Microsoft YaHei", 9),
                ForeColor = Color.FromArgb(120, 120, 120),
                TextAlign = ContentAlignment.MiddleCenter,
                Height = 20,
                BackColor = Color.Transparent
            };
            infoPanel.Controls.Add(infoLabel);

            var filler = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            infoPanel.Controls.Add(filler);
        }

        // 名称输入框回车键事件
        private void txtStoreName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
            }
        }

        // 复制按钮大小变化事件
        private void btnCopyStoreName_SizeChanged(object sender, EventArgs e)
        {
            Rectangle rect = new Rectangle(0, 0, btnCopyStoreName.Width, btnCopyStoreName.Height);
            using (GraphicsPath path = CreateRoundedRectPath(rect, 6))
            {
                btnCopyStoreName.Region = new Region(path);
            }
        }

        // 复制按钮点击事件
        private void btnCopyStoreName_Click(object sender, EventArgs e)
        {
            // 复制名称到名称输入框
            txtStoreName.Text = currentStoreName;
            txtStoreName.Focus();
            txtStoreName.SelectionStart = txtStoreName.Text.Length;

            // 仅保留“复制名称到名称输入框”的逻辑，删除剪贴板操作和提示弹窗
            txtStoreName.Text = currentStoreName;
            txtStoreName.Focus();
            txtStoreName.SelectionStart = txtStoreName.Text.Length;
        }

        private Image CreateIconImage()
        {
            Bitmap bmp = new Bitmap(40, 40);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(new SolidBrush(Color.FromArgb(13, 71, 161)), 0, 0, 40, 40);

                using (Pen p = new Pen(Color.White, 3))
                {
                    g.DrawEllipse(p, 10, 10, 20, 20);
                    g.DrawLine(p, 20, 5, 20, 10);
                    g.DrawLine(p, 20, 30, 20, 35);
                    g.DrawLine(p, 5, 20, 10, 20);
                    g.DrawLine(p, 30, 20, 35, 20);
                }
            }
            return bmp;
        }

        // 颜色定义
        private readonly Color ColorSuccess = Color.FromArgb(76, 175, 80);
        private readonly Color ColorSuccessHover = Color.FromArgb(67, 160, 71);
        private readonly Color ColorDanger = Color.FromArgb(244, 67, 54);
        private readonly Color ColorDangerHover = Color.FromArgb(229, 57, 53);
        private readonly Color ColorPrimary = Color.FromArgb(33, 150, 243);
        private readonly Color ColorPrimaryHover = Color.FromArgb(30, 136, 229);
        private readonly Color ColorSecondary = Color.FromArgb(158, 158, 158);
        private readonly Color ColorSecondaryHover = Color.FromArgb(117, 117, 117);
        private readonly Color ColorDisabled = Color.FromArgb(189, 189, 189);

        // 创建按钮
        private Button CreateButton(string text, int width, int height)
        {
            var btn = new Button
            {
                Text = text,
                Font = new Font("Microsoft YaHei", 10f, FontStyle.Bold),
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = Color.FromArgb(66, 133, 244),
                Cursor = Cursors.Hand
            };

            btn.FlatAppearance.BorderSize = 0;
            btn.MouseEnter += new EventHandler(btn_MouseEnter);
            btn.MouseLeave += new EventHandler(btn_MouseLeave);
            SetButtonRoundedRegion(btn);
            btn.Paint += new PaintEventHandler(btn_Paint);
            return btn;
        }

        // 按钮通用鼠标进入事件
        private void btn_MouseEnter(object sender, EventArgs e)
        {
            ((Button)sender).BackColor = Color.FromArgb(51, 102, 204);
        }

        // 按钮通用鼠标离开事件
        private void btn_MouseLeave(object sender, EventArgs e)
        {
            ((Button)sender).BackColor = Color.FromArgb(66, 133, 244);
        }

        // 按钮绘制事件
        private void btn_Paint(object sender, PaintEventArgs e)
        {
            Button btn = (Button)sender;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = btn.ClientRectangle;
            TextRenderer.DrawText(g, btn.Text, btn.Font, rect, btn.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // 按钮绘制方法
        private void DrawButton(Button btn, Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.Clear(btn.Parent?.BackColor ?? Color.White);

            Rectangle rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
            using (GraphicsPath path = CreateRoundedRectPath(rect, 8))
            {
                using (SolidBrush brush = new SolidBrush(btn.BackColor))
                {
                    g.FillPath(brush, path);
                }
                using (Pen borderPen = new Pen(Color.FromArgb(30, Color.Black), 0.5f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            var textRect = new Rectangle(0, 0, btn.Width, btn.Height);
            TextRenderer.DrawText(g, btn.Text, btn.Font, textRect, btn.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // 设置按钮圆角区域
        private void SetButtonRoundedRegion(Button btn)
        {
            Rectangle rect = new Rectangle(0, 0, btn.Width, btn.Height);
            using (GraphicsPath path = CreateRoundedRectPath(rect, 8))
            {
                btn.Region = new Region(path);
            }
        }

        // 创建圆角矩形路径
        private GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int diameter = radius * 2;
            if (diameter > rect.Width) diameter = rect.Width;
            if (diameter > rect.Height) diameter = rect.Height;

            Rectangle arcRect = new Rectangle(rect.X, rect.Y, diameter, diameter);
            path.AddArc(arcRect, 180, 90);
            arcRect.X = rect.Right - diameter;
            path.AddArc(arcRect, 270, 90);
            arcRect.Y = rect.Bottom - diameter;
            path.AddArc(arcRect, 0, 90);
            arcRect.X = rect.Left;
            path.AddArc(arcRect, 90, 90);
            path.CloseFigure();
            return path;
        }

        // 设置按钮样式
        private void SetButtonStyle(Button btn, ButtonStyle style, bool enabled = true)
        {
            btn.Enabled = enabled;
            btn.Font = new Font("Microsoft YaHei", 10f, FontStyle.Regular);
            if (!enabled)
            {
                btn.BackColor = ColorDisabled;
                btn.ForeColor = Color.White;
                btn.Cursor = Cursors.Default;
                btn.FlatAppearance.BorderColor = ColorDisabled;
                RemoveButtonEvents(btn);
                btn.Invalidate();
                return;
            }

            Color normalColor, hoverColor;
            switch (style)
            {
                case ButtonStyle.Success:
                    normalColor = ColorSuccess;
                    hoverColor = ColorSuccessHover;
                    break;
                case ButtonStyle.Danger:
                    normalColor = ColorDanger;
                    hoverColor = ColorDangerHover;
                    break;
                case ButtonStyle.Primary:
                    normalColor = ColorPrimary;
                    hoverColor = ColorPrimaryHover;
                    break;
                default:
                    normalColor = ColorSecondary;
                    hoverColor = ColorSecondaryHover;
                    break;
            }

            btn.BackColor = normalColor;
            btn.ForeColor = Color.White;
            btn.Cursor = Cursors.Hand;
            btn.FlatAppearance.BorderColor = normalColor;
            RemoveButtonEvents(btn);

            btn.MouseEnter += delegate (object sender, EventArgs e)
            {
                if (btn.Enabled)
                {
                    btn.BackColor = hoverColor;
                    btn.FlatAppearance.BorderColor = hoverColor;
                    btn.Invalidate();
                }
            };
            btn.MouseLeave += delegate (object sender, EventArgs e)
            {
                if (btn.Enabled)
                {
                    btn.BackColor = normalColor;
                    btn.FlatAppearance.BorderColor = normalColor;
                    btn.Invalidate();
                }
            };
            btn.MouseDown += delegate (object sender, MouseEventArgs e)
            {
                if (btn.Enabled)
                {
                    var pressedColor = Color.FromArgb(Math.Max(0, hoverColor.R - 20),
                                                    Math.Max(0, hoverColor.G - 20),
                                                    Math.Max(0, hoverColor.B - 20));
                    btn.BackColor = pressedColor;
                    btn.FlatAppearance.BorderColor = pressedColor;
                    btn.Invalidate();
                }
            };
            btn.MouseUp += delegate (object sender, MouseEventArgs e)
            {
                if (btn.Enabled)
                {
                    bool isHovering = btn.ClientRectangle.Contains(btn.PointToClient(Cursor.Position));
                    var finalColor = isHovering ? hoverColor : normalColor;
                    btn.BackColor = finalColor;
                    btn.FlatAppearance.BorderColor = finalColor;
                    btn.Invalidate();
                }
            };
            btn.Invalidate();
        }

        // 按钮样式枚举
        public enum ButtonStyle
        {
            Primary,
            Success,
            Danger,
            Secondary
        }

        // 移除按钮事件
        private void RemoveButtonEvents(Button btn)
        {
            var field = typeof(Control).GetField("EVENT_MOUSEENTER", BindingFlags.Static | BindingFlags.NonPublic);
            if (field != null)
            {
                var key = field.GetValue(null);
                var events = typeof(Control).GetProperty("Events", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(btn, null);
                if (events != null)
                {
                    var removeHandler = events.GetType().GetMethod("RemoveHandler");
                    if (removeHandler != null)
                    {
                        removeHandler.Invoke(events, new object[] { key, null });
                    }
                }
            }
            btn.MouseEnter -= new EventHandler(btn_MouseEnter);
            btn.MouseLeave -= new EventHandler(btn_MouseLeave);
            btn.MouseDown -= new MouseEventHandler(btn_MouseDown);
            btn.MouseUp -= new MouseEventHandler(btn_MouseUp);
        }

        // 按钮鼠标按下事件（用于移除事件）
        private void btn_MouseDown(object sender, MouseEventArgs e) { }

        // 按钮鼠标释放事件（用于移除事件）
        private void btn_MouseUp(object sender, MouseEventArgs e) { }

        private void ApplyRoundedCorners(Button button, int radius)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.FillMode = FillMode.Alternate;
                int diameter = radius * 4;
                Rectangle bounds = new Rectangle(0, 0, button.Width, button.Height);

                path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
                path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
                path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();
                button.Region = new Region(path);
            }
        }

        // 检查服务状态
        private void CheckServiceStatus()
        {
            try
            {
                ServiceController sc = new ServiceController(ServiceName);
                switch (sc.Status)
                {
                    case ServiceControllerStatus.Running:
                        lblStatus.Text = "已连接SD-WAN网络";
                        lblStatus.ForeColor = ColorSuccess;
                        UpdateStatusIcon(Color.Green);
                        lblDisplayStoreName.ForeColor = ColorSuccess;
                        lblDisplayCode.ForeColor = ColorSuccess;
                        btnInstallUninstall.Text = "卸载服务";
                        SetButtonStyle(btnInstallUninstall, ButtonStyle.Secondary, true);
                        btnToggleService.Text = "停止服务";
                        SetButtonStyle(btnToggleService, ButtonStyle.Danger, true);
                        break;
                    case ServiceControllerStatus.Stopped:
                        lblStatus.Text = "未连接SD-WAN网络";
                        lblStatus.ForeColor = ColorDanger;
                        UpdateStatusIcon(Color.Red);
                        lblDisplayStoreName.ForeColor = ColorDanger;
                        lblDisplayCode.ForeColor = ColorDanger;
                        btnInstallUninstall.Text = "卸载服务";
                        SetButtonStyle(btnInstallUninstall, ButtonStyle.Secondary, true);
                        btnToggleService.Text = "启动服务";
                        SetButtonStyle(btnToggleService, ButtonStyle.Success, true);
                        break;
                    default:
                        lblStatus.Text = "请先安装组网服务";
                        lblStatus.ForeColor = ColorSecondary;
                        UpdateStatusIcon(Color.Gray);
                        lblDisplayStoreName.ForeColor = ColorSecondary;
                        lblDisplayCode.ForeColor = ColorSecondary;
                        btnInstallUninstall.Text = "安装服务";
                        SetButtonStyle(btnInstallUninstall, ButtonStyle.Primary, true);
                        btnToggleService.Text = "启动服务";
                        SetButtonStyle(btnToggleService, ButtonStyle.Secondary, false);
                        break;
                }
            }
            catch
            {
                lblStatus.Text = "请先安装组网服务";
                lblStatus.ForeColor = ColorSecondary;
                UpdateStatusIcon(Color.Gray);
                lblDisplayStoreName.ForeColor = ColorSecondary;
                lblDisplayCode.ForeColor = ColorSecondary;
                btnInstallUninstall.Text = "安装服务";
                SetButtonStyle(btnInstallUninstall, ButtonStyle.Primary, true);
                btnToggleService.Text = "启动服务";
                SetButtonStyle(btnToggleService, ButtonStyle.Secondary, false);
            }
            UpdateDisplay();
        }

        private void UpdateDisplay()
        {
            lblDisplayStoreName.Text = !IsNullOrWhiteSpace(currentStoreName)
                ? "名称: " + currentStoreName
                : "名称: ";

            lblDisplayCode.Text = !IsNullOrWhiteSpace(currentCode)
                ? "编码: " + currentCode
                : "编码: ";
        }

        private void UpdateStatusIcon(Color color)
        {
            if (statusIcon != null)
            {
                statusIcon.Image = CreateStatusIcon(color);
            }
        }

        private Image CreateStatusIcon(Color color)
        {
            Bitmap bmp = new Bitmap(42, 42);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.FillEllipse(Brushes.White, 0, 0, 42, 42);
                g.DrawEllipse(new Pen(Color.FromArgb(220, 220, 220)), 0, 0, 41, 41);

                if (color == Color.Green)
                {
                    g.FillEllipse(new SolidBrush(Color.FromArgb(230, 245, 230)), 6, 6, 30, 30);
                    using (Pen p = new Pen(Color.Green, 3.5f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, 12, 21, 19, 28);
                        g.DrawLine(p, 19, 28, 30, 15);
                    }
                }
                else if (color == Color.Red)
                {
                    g.FillEllipse(new SolidBrush(Color.FromArgb(255, 235, 235)), 6, 6, 30, 30);
                    using (Pen p = new Pen(Color.Red, 3.5f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, 12, 12, 30, 30);
                        g.DrawLine(p, 30, 12, 12, 30);
                    }
                }
                else
                {
                    g.FillEllipse(new SolidBrush(Color.FromArgb(240, 240, 240)), 6, 6, 30, 30);
                    using (Pen p = new Pen(Color.Gray, 2.5f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawArc(p, 12, 10, 18, 18, 45, 270);
                        g.FillEllipse(Brushes.Gray, 21, 30, 4, 4);
                    }
                }
            }
            return bmp;
        }

        // 生成15位随机机器码（包含大写字母、小写字母、数字）
        private string GenerateRandomCode()
        {
            // 字符集：大写字母(A-Z) + 小写字母(a-z) + 数字(0-9)，确保多样性
            const string charSet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            Random random = new Random();
            StringBuilder codeBuilder = new StringBuilder(15); // 容量改为15，匹配目标长度

            // 循环15次，每次随机取1个字符，拼接成15位机器码
            for (int i = 0; i < 15; i++)
            {
                int randomIndex = random.Next(charSet.Length); // 随机获取字符集索引
                codeBuilder.Append(charSet[randomIndex]); // 追加字符到结果中
            }

            return codeBuilder.ToString(); // 返回15位混合机器码
        }

        private void BtnInstallUninstall_Click(object sender, EventArgs e)
        {
            if (btnInstallUninstall.Text == "安装服务")
            {
                if (IsNullOrWhiteSpace(txtStoreName.Text))
                {
                    MessageBox.Show("请输入名称", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    string currentDir = Directory.GetCurrentDirectory();
                    currentStoreName = txtStoreName.Text.Trim();

                    // 仅当currentCode为空时才生成新编码
                    if (IsNullOrWhiteSpace(currentCode))
                    {
                        currentCode = GenerateRandomCode();
                    }

                    SaveConfig();

                    // 使用当前值（默认值或自定义配置值）
                    string options = "--config-server udp://" + currentServerAddress + ":22020/" + currentServerName +
                                   " --hostname \"" + currentStoreName + "\"" +
                                   " --machine-id " + currentCode;

                    ExecuteCommand(NssmPath + " install " + ServiceName + " \"" + Path.Combine(currentDir, ExePath) + "\"", true);
                    ExecuteCommand(NssmPath + " set " + ServiceName + " AppParameters \"" + options + "\"", true);
                    ExecuteCommand(NssmPath + " set " + ServiceName + " Description \"EasyTier 核心服务\"", true);
                    ExecuteCommand(NssmPath + " set " + ServiceName + " AppDirectory \"" + Path.Combine(currentDir, "bin") + "\"", true);
                    ExecuteCommand(NssmPath + " set " + ServiceName + " Start SERVICE_AUTO_START", true);
                    ExecuteCommand(NssmPath + " start " + ServiceName, true);

                    MessageBox.Show("服务安装成功，机器编码为：" + currentCode, "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    txtStoreName.Text = "";
                    UpdateDisplay();
                    CheckServiceStatus();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("安装失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                if (MessageBox.Show("确定要卸载服务吗?", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try
                    {
                        ExecuteCommand(NssmPath + " stop " + ServiceName, true);
                        ExecuteCommand(NssmPath + " remove " + ServiceName + " confirm", true);
                        UpdateDisplay();
                        MessageBox.Show("服务已卸载", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        CheckServiceStatus();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("卸载失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void BtnToggleService_Click(object sender, EventArgs e)
        {
            try
            {
                ServiceController sc = new ServiceController(ServiceName);
                if (sc.Status == ServiceControllerStatus.Running)
                {
                    ExecuteCommand(NssmPath + " stop " + ServiceName, true);
                    MessageBox.Show("服务已停止", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    ExecuteCommand(NssmPath + " start " + ServiceName, true);
                    MessageBox.Show("服务已启动", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                CheckServiceStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("操作失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExecuteCommand(string command, bool silent = false)
        {
            Process process = new Process();
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                WindowStyle = ProcessWindowStyle.Hidden,
                FileName = "cmd.exe",
                Arguments = "/C " + command,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            if (!silent)
            {
                startInfo.RedirectStandardOutput = true;
                startInfo.RedirectStandardError = true;
            }

            process.StartInfo = startInfo;
            process.Start();

            if (!silent)
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (!string.IsNullOrEmpty(error))
                {
                    throw new Exception(error);
                }
            }
            else
            {
                process.WaitForExit();
            }
        }
    }

    static class Program
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        private const int SW_RESTORE = 9;
        private static Mutex mutex = null;
        private const string AppMutexName = "Global\\EasyTierManager_UniqueInstanceMutex";

        [STAThread]
        static void Main()
        {
            // .NET 3.5 兼容的单实例检测实现
            bool createdNew = true;
            try
            {
                // 尝试创建互斥体，如果已存在则会抛出异常
                mutex = new Mutex(true, AppMutexName, out createdNew);
            }
            catch (UnauthorizedAccessException)
            {
                // 没有权限访问现有互斥体，说明已存在实例
                createdNew = false;
            }
            catch (Exception)
            {
                // 其他异常，默认允许创建新实例
                createdNew = true;
            }

            if (!createdNew)
            {
                // 已存在实例，激活它
                ActivateExistingInstance();
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            finally
            {
                if (mutex != null)
                {
                    mutex.Close();
                }
            }
        }

        static void ActivateExistingInstance()
        {
            Process current = Process.GetCurrentProcess();
            foreach (Process process in Process.GetProcessesByName(current.ProcessName))
            {
                if (process.Id == current.Id)
                    continue;

                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    if (IsIconic(process.MainWindowHandle))
                    {
                        ShowWindow(process.MainWindowHandle, SW_RESTORE);
                    }
                    SetForegroundWindow(process.MainWindowHandle);
                    break;
                }
            }
        }
    }
}
